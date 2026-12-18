# Aktivitetslogg — teknisk beskrivelse

## Løsningsoversikt

Aktivitetsloggen er en hendelseslogg over alle tilgangsendringer i Access Management — tildelinger, delegeringer og forespørsler, inkludert pakke-, ressurs- og instansnivå. Den svarer på «hvem gjorde hva med tilgangene mine, når» for sluttbrukere, support og interne verktøy.

### Hvordan hendelsene skrives

23 AFTER-triggere på de 10 kildetabellene skriver hendelser i samme transaksjon som endringen selv — ingen applikasjonskode kan glemme å logge, og backend-jobber, import og synk fanges også. Attribusjonen gjenbruker audit-mekanismen som allerede står i produksjon: INSERT leser radens egne audit-kolonner, UPDATE leser sesjonsvariabler satt av EF ved lagring, DELETE leser audit-konteksten fra sesjonens temp-tabell. Navnesnapshots for parter slås opp fra live-tabellene med fallback til historikkskjemaet når foreldre-raden allerede er slettet (kaskader). Feiler triggeren, rulles hele endringen tilbake — samme garanti som audit. All trigger-DDL versjoneres gjennom EF-migreringene via den samme SQL-generatoren som lager audit-triggerne.

### Lagring og partisjonering

Én range-partisjonert tabell (`dbo.activitylog`) på hendelsestidspunktet, med denormaliserte navnesnapshots for partene (fra/til/via/utført av) — spørringer trenger ingen joins, og partsnavnene leses slik de var da hendelsen skjedde. Roller, pakker og ressurser lagres bare som id-er: navnene slås opp når loggen leses, gjeldende og på leserens språk (se **Berikelse** under). Operasjons-id og parent-id lagres på radene for fremtidig gruppering av hendelser.

Partisjonsoppsettet har tre deler:

- **Årlige partisjoner 2000–2025** bærer backfillet historikk. Disse dataene skrives én gang av backfillen og endres aldri, og historiske spørringer er sjeldne — månedlig granularitet her ville gitt 300+ partisjoner uten gevinst; årlig gir 26.
- **Månedlige partisjoner fra 2026-01** bærer levende data. De fleste spørringer treffer nyere tidsintervaller, så partition pruning holder dem på noen få små partisjoner, indeksene per partisjon forblir små, og fremtidig arkivering kan detache én måned om gangen.
- **En default-partisjon** fanger alt utenfor de opprettede intervallene, slik at en forretningstransaksjon aldri kan feile på manglende partisjon.

Migreringen oppretter alt dette på forhånd, inkludert månedlige partisjoner 24 måneder frem. Løpende vedlikehold er funksjonen `dbo.activitylog_ensure_month_partitions(months_ahead)` (SECURITY DEFINER, kjørbar av app-rollen), som oppretter manglende måneder frem til horisonten og bare *oppretter* partisjoner. Den returnerer `(created, skipped)`: en måned hoppes over når default-partisjonen allerede har rader i perioden, mens alle andre feil kastes videre i stedet for å svelges. Appens init-kjøring kaller den med 24 måneders horisont etter migreringene (`ActivityLogPartitionMaintenance` i `Init()` i `Program.cs`), så hver deploy til hvert miljø fyller bufferen opp igjen — det finnes ingen plan å vedlikeholde. En overhoppet måned stopper ikke deployen; init logger en warning, og radene må flyttes ut av default-partisjonen før partisjonen for den måneden kan opprettes. Å koble på en partisjon tar ACCESS EXCLUSIVE på default-partisjonen, og holder den mens partisjonen skannes, så kallet setter en `lock_timeout` på 5 sekunder (lesinger stiller seg ikke i kø bak en lås som venter) og en `statement_timeout` på 30 sekunder (skanning av en default-partisjon full av rader kan ikke blokkere lesinger lenge). Slår en av dem til, rulles kallet tilbake, init logger en warning og neste deploy prøver igjen; gjentatte tidsavbrudd stopper påfyllingen, så sjekk både default-partisjonen for rader (som må flyttes ut manuelt) og `dbo.activitylog` for langvarige spørringer. Den manuelle FFB-jobben kjører uten tidsavbrudd, så kjør den utenom de travleste timene hvis default-partisjonen har mange rader. FFB-jobben `ActivityLogPartitions` kaller den samme funksjonen og kan kjøres manuelt fra backfill-siden, der en overhoppet måned får kjøringen til å feile synlig. Retention er ubegrenset inntil videre, så det finnes bevisst ingen opprydnings-/detach-jobb — den kommer sammen med en retention-beslutning. Skulle det gå lenger enn 24-månedersbufferen mellom to deployer, lander skrivinger bare i default-partisjonen (ingenting feiler), men de månedene må da flyttes ut av den manuelt før partisjonene deres kan opprettes.

### Hendelsestypekatalogen

38 hendelsestyper (kombinasjoner av type/subtype/hendelse/status) med navn og beskrivelse på bokmål, nynorsk og engelsk, definert i kodekonstanter og seedet inn i en hjelpetabell (`dbo.activitytype`). Setningsmalen for hendelsesteksten finnes bare i kode (`ActivityLogTextTemplates`) og lagres verken i katalogtabellen eller i oversettelsestabellen. Loggen beholder sine fire rå dimensjonskolonner; katalogen er et rent oppslagslag — typedefinisjoner kan endres uten å røre en tabell med ~86 millioner rader.

### Historikk og utrulling

En backfill-jobb genererer hendelser fra eksisterende data, med en read-only analysemodus først (PROD ≈ 86,6 millioner hendelser, omtrent 50–80 GB — håndterbart). Den går gjennom hver kildetabell noen id-er om gangen og setter inn hver batch rett i loggen, så den begynner å skrive med en gang og holder aldri en lang transaksjon. Siste id lagres etter hver batch, så en stoppet kjøring fortsetter der den slapp. Partsnavn på backfillede hendelser løses opp **per hendelsestidspunkt** fra audit-historikken (versjonen som gjaldt ved hendelsen vinner), så de bærer samme punkt-i-tid-snapshots som trigger-skrevne hendelser — med den presisjonen audit-historikken selv har (raw-SQL-skrivere som aldri oppdaterte audit-kolonnene forblir upresise). Et manuelt install-/rollback-skript installerer hele skjemaet i testmiljøer uten EF-migreringsbokføring, slik at triggere, analyse og backfill kan prøves i stor skala før den ekte migreringen shippes; vakter avviser begge operasjonene i ethvert EF-forvaltet miljø. Install-skriptet bærer migreringens SQL-filer (`ActivityLogFunctions.sql`, `ActivityLogPartitions.sql`) ordrett — en endring ett sted må speiles byte for byte.

### Dogfooding

FFB-verktøyet har en komplett side mot alle miljøer — party-anker med retning, hendelsestype-velger (tre med kaskade-valg og beskrivelser), filtervelgere drevet av filterverdi-endepunktene, og gruppering på operasjon/parent. Det er her UX-flyten frontend skal bygge er verifisert.

### Vurderte alternativer

- **Logging fra applikasjonskoden** — forkastet: mange skriveveier (API-er, jobber, import, A2-synk) gjør det lett å miste hendelser, og loggingen skjer utenfor transaksjonen.
- **Outbox/event-basert** — forkastet: eventual consistency og flere bevegelige deler, og driftserfaringen viser allerede at outbox-løsningen er skjør. (Loggen vurderes faktisk som nytt datagrunnlag for varsling, ikke omvendt.)
- **Avlede loggen fra audit-/historikktabellene ved lesing** — forkastet: ville krevd temporale joins over 10+ tabeller per spørring over ~86 millioner hendelser, uten stabile hendelsesbegreper og uten navnesnapshots.
- **CDC/logisk replikering** — forkastet: ny infrastruktur, forsinkelse, og berikelseslaget ville trengtes uansett.

**Hvorfor triggere vant:** komplett (fanger alle skriveveier, også manuelle), atomisk (samme transaksjon, samme garanti som audit), korrekte snapshots på hendelsestidspunktet, én lese-optimalisert tabell uten joins — og null ny infrastruktur, siden mønsteret (trigger-DDL i migreringer, audit-attribusjon) allerede er bevist i dette skjemaet.

## Sluttbruker-API (v2-områder)

Sluttbrukerflaten er delt i tre **områder**, hvert montert under sin domenerot i v2-API-et (`Controllers/V2`, `accessmanagement/api/v{version}/enduser/…`). Området er autorisasjonsgrensen og avgjør hvilken del av loggen som finnes der — det er ingen typefilter på tvers av områder:

| Områderot | Hendelser | Feature-flagg | Autorisasjon |
|---|---|---|---|
| `…/enduser/connections/activitylog` | Assignment + Delegation (maskinportenschema-hendelser ekskludert) | `AccessManagement.Enduser.ConnectionsActivityLogApi` | Connections-modellen nøklet på `direction`: retningsstyrte lesescopes + personregelen for tilgangsstyrere, + tilgangsstyring-les for party |
| `…/enduser/request/activitylog` | Tilgangsforespørsler inkl. pakke-/tjenestebarn og statusendringer | `AccessManagement.Enduser.RequestActivityLogApi` | De eksisterende requests-lesescopene + tilgangsstyring-les for party, som naboendepunktene for forespørsler |
| `…/enduser/maskinporten/activitylog` | Maskinportenschema-delegeringer (Supplier-rolle-utsnittet) | `AccessManagement.Enduser.MaskinportenActivityLogApi` | Retningsstyrte maskinporten-scopes som naboendepunktene — supplier-les for `direction=from`, consumer-les for `direction=to` — + maskinporten-PDP-les |

Hvert område eksponerer de samme fire rutene:

| Rute | Formål |
|---|---|
| `GET {area}` | Områdets logghendelser, nyeste først |
| `GET {area}/filter/{field}` | Verdiene som forekommer i partyens utsnitt for ett filterfelt |
| `GET {area}/filter/fields` | Filterfeltene området tilbyr (statisk, anonym, cachet 1 t) |
| `GET {area}/types` | Katalogoppføringene området tar imot som `typeId`-input (statisk, anonym, cachet 1 t) |

### 1. Hovedspørring — `GET {area}`

Returnerer områdets logghendelser for partyen, sortert nyeste først (`when` synkende, id som tiebreaker).

**Forankring:** `party` og `direction` er begge **påkrevd**. `direction` er `from` (gitt av partyen) eller `to` (mottatt av partyen) — retningsscopene og personregelen for tilgangsstyrere nøkler på denne parameteren, og `via` kommer tilbake med klientadministrasjonsbehovet. `from` og `to` er rene motpartsfiltre: de kan være lik party (selv-hendelser er en gyldig spørring), og servicen overskriver den forankrede siden med party.

**Filtre** (alle kan gjentas; verdier innenfor én parameter OR-es, ulike parametere AND-es):

| Parameter | Type | Matcher |
|---|---|---|
| `typeId` | guid | Oppføringer i hendelsestypekatalogen — se ekspansjonsreglene under |
| `type` / `subtype` / `trigger` / `status` | enum | De rå dimensjonskolonnene |
| `from` / `to` / `via` / `by` / `role` / `package` / `resource` | guid | Tilhørende id-kolonne |
| `source` | guid | Systemet/kanalen endringen kom gjennom |
| `operation` | string | Operasjons-id (trace) — alle hendelser skrevet av én brukerhandling |
| `instance` | string | Instans-URN |
| `itemId` / `parentId` | guid | Den berørte raden / dens hovedrad |
| `after` / `before` | datetime | Grenser på `when` |

**typeId-ekspansjon:** hver `typeId` peker på én katalogoppføring og ekspanderes til hele `(type, subtype, trigger, status)`-kombinasjonen; flere verdier OR-es som komplette kombinasjoner. En katalogoppføring med `subtype = null` matcher bare hovedrad-hendelser (eksakt null-match), mens `status = null` er et wildcard som matcher enhver status. Ukjente id-er — og id-er utenfor områdets aksepterte sett (`GET {area}/types`) — gir `400`.

**Paging:** sidebasert via `pageSize` (default 100, begrenset til 1–1000) og `pageNo` (0-basert). Responsen er den standard paginerte konvolutten: elementene pluss `links.next`, en absolutt URL som bare finnes når det er flere hendelser. Verten er det konfigurerte plattform-vertsnavnet (`https://platform.{GeneralSettings:Hostname}`), samme konvensjon som de andre endepunktene som bygger lenker, fulgt av requestens sti og query med `pageNo` inkrementert. Requestens eget skjema og vertsnavn brukes ikke, siden de bak proxy-kjeden har vist en intern adresse; uten konfigurert vertsnavn, som lokalt, er de fallback.

**Responselementer** (`ActivityLogDto`): hendelsesdimensjonene (`type`, `subtype`, `trigger`, `status`), `when`, aktør og kanal (`byId`/`byName`, `sourceId`/`sourceName`), `operationId`, relasjonen med navnesnapshots for partene (`fromId`/`fromName`/`fromType`, `toId`/`toName`/`toType`, `viaId`/`viaName`/`viaType`) og rollene (`roleId`/`roleName`, `viaRoleId`/`viaRoleName`), objektet (`packageId`/`packageName`, `resourceId`/`resourceName`, `instanceId`), radidentitet (`itemId`, `parentId`), en `details`-JSON (forrige status, forespørselshandling, proveniens), og `activityTypeId` — katalogoppføringen slått opp med mest-spesifikk-vinner-regelen (eksakt statusmatch, ellers status-null-fallbacken), slik at klienter kan vise katalognavn/-beskrivelse uten å mappe rådimensjonene selv — og `text`, hendelsen som én setning på forespurt språk (`Accept-Language`). `roleName`, `viaRoleName`, `packageName`, `resourceName` og `text` fylles bare med `enrich=true`.

**Berikelse:** `enrich=true` fyller navnene på roller, pakker og ressurser og hendelsesteksten; uten den er de `null`, og bare id-ene serveres. Navnene er de gjeldende, på språket i `Accept-Language` med bokmål som reserve, slått opp én gang per side: roller og pakker fra konstantene med oversettelser (en pakke som slettes av `RemoveObsoletePackages`, beholder navnet i `StaticDataIngest.ObsoletePackages`), ressurser fra ressurstabellen og oversettelsene, cachet i 30 minutter. En id som ikke lenger finnes (slettet rad) får `null` som navn. Partsnavn (`from`, `to`, `via`, `by`) er snapshots og serveres uansett.

**Hendelsestekst:** hver katalogoppføring har en mal i `ActivityLogTextTemplates`, som `{to} fikk enkelttjenesten «{resource}» hos {from} tildelt av {by}`, som fylles i én omgang fra partenes navnesnapshots (`{from}`, `{to}`, `{via}`, `{by}`) og de berikede navnene (`{role}`, `{package}`, `{resource}`), alt på samme språk. Setningen navngir alle parter i tredjeperson og tiltaler aldri leseren, så samme hendelse leses likt uansett hvilken `direction` den hentes med. Et manglende navn blir et nøytralt ord (`ukjent`, `ukjend`, `unknown`); en hendelse uten katalogoppføring får `text: null`. Teksten er ren tekst: klienter viser den som tekst, aldri som HTML.

```
GET /accessmanagement/api/v2/enduser/connections/activitylog?party={party}&direction=from&typeId={guid}&after=2026-01-01T00:00:00Z&pageSize=50
```

### 2. Filterverdi-endepunktene — `GET {area}/filter/{field}`

*(De returnerer de distinkte verdiene som forekommer i loggen, avgrenset til gjeldende søk.)*

Returnerer de distinkte `(id, name)`-parene som forekommer i partyens utsnitt av området for ett felt, slik at filtervelgere bare tilbyr verdier som faktisk gir treff. `field` må være blant feltene området tilbyr (`GET {area}/filter/fields`) — maskinporten-området tilbyr f.eks. ikke `role`, siden Supplier-rollen er låst; alt annet gir `400`.

- **Samme filterflate som hovedspørringen** — party, direction og alle filterparametere gjelder, så velgeren snevres inn sammen med søket brukeren allerede har bygget.
- **Eget-felt-regelen:** filteret for feltet som slås opp ignoreres (et oppslag på `package` ser bort fra ethvert `package`-filter), slik at brukere kan utvide et flervalg uten at listen kollapser til det de alt har valgt. `party`-ankeret ignoreres aldri.
- **`term`:** case-insensitivt delstrengsøk kun på navn. For `role`, `package` og `resource` matcher det gjeldende navn på alle språk, så et søk finner verdien uansett hvilket språk brukeren leser på.
- **`orderBy`:** `Name` (default, alfabetisk — stabil på tvers av sider) eller `When` (nyeste forekomst per verdi først — nye hendelser kan forskyve sider).
- **Duplikater er tilsiktet for parter:** partsnavn er snapshots fra hendelsestidspunktet, så samme part-id kan gjenta seg med ulike navn (f.eks. etter navnebytte); alle par returneres slik at hver historisk etikett er søkbar. Verdier for `role`, `package` og `resource` er unike id-er med gjeldende navn, og navnene for `source` og `activitytype` kommer fra de respektive katalogene.
- **Språk:** verdier for `activitytype`, `role`, `package` og `resource` navngis på språket i `Accept-Language` (bokmål, nynorsk, engelsk), med bokmål som reserve. Partsnavn er snapshots og oversettes aldri.
- **Supplier-rollen dukker aldri opp som verdi:** maskinportenschema-hendelser når aldri de vanlige flatene (se tverrgående oppførsel), så rollen deres tilbys heller ikke.
- **Paging og konvolutt:** identisk med hovedspørringen (`pageSize`/`pageNo`, `links.next`).

```
GET /accessmanagement/api/v2/enduser/connections/activitylog/filter/package?party={party}&direction=from&term=skatt&pageSize=20
```

### 3. Områdediscovery — `GET {area}/filter/fields` og `GET {area}/types`

`filter/fields` lister filterfeltene området tilbyr (de gyldige verdiene for filterruten), og `types` lister katalogoppføringene området tar imot som `typeId`-input — `ActivityTypeDto` med `id`, nøkkelfeltene (`type`, `subtype`, `trigger`, `status`), `name` og `description`. Maskinporten-utsnittet kan ikke avledes fra den globale katalogen (Supplier-hendelser deler assignment-typen), og derfor serverer hvert område sin egen aksepterte delmengde.

Begge er statisk metadata uten persondata, derfor anonyme og respons-cachet (1 time, alle lokasjoner; `types` varierer på `Accept-Language`). `types` serverer `name` og `description` på forespurt språk — bokmål, nynorsk eller engelsk, oversatt i minnet fra de samme konstantlistene som ingest skriver til oversettelsestabellen. Innholdet endres bare ved deploy; kilden er `ActivityTypeConstants`, som også seeder hjelpetabellen `dbo.activitytype`.

```
GET /accessmanagement/api/v2/enduser/maskinporten/activitylog/types
```

### Tverrgående oppførsel

- **Én serviceflate per område, og utsnittene blandes aldri:** servicen eksponerer connections-, request- og maskinporten-flater over én kjerne. Hver klemmer typer og katalogkombinasjoner strukturelt til sitt utsnitt — de kan bare snevre til en tom side, aldri utvide — connections- og request-flatene ekskluderer alltid Supplier-rollen (brukt utelukkende for maskinportenschema-delegeringer), og maskinporten-flaten serverer kun den. Det finnes ingen opt-in; ingen kallerkombinasjon kan blande utsnitt eller lekke hendelser mellom områder, selv forbi kontrollervalidering.
- **Validering:** tom `party`, manglende/`via` `direction`, `typeId`-verdier utenfor området, og filterfelt området ikke tilbyr gir alle `400` med problem details. Retningsscopene nøkler på samme `direction`-parameter, så på connections- og maskinporten-områdene avvises en spørring uten gyldig direction med `403` før valideringen kjører.
- **Feature-flagg:** ett per område — `AccessManagement.Enduser.{Connections|Request|Maskinporten}ActivityLogApi` — alle deklarert i appens egen terraform sammen med de andre AccessManagement-flaggene (opprettes avslått; togles per miljø i App Configuration). Portal-frontenden bruker de samme områdeendepunktene; det finnes ingen egen intern flate.
- **Sortering:** `(when desc, id desc)` — en total, stabil rekkefølge. Sidetraversering bruker OFFSET, så hendelser som kommer inn underveis kan forskyve rader mellom sider; lås vinduet med `before` (og `after`) når en stabil gjennomgang av en levende logg er viktig.
- **Ingen joins ved lesing:** hendelsene kommer fra én range-partisjonert tabell, og partsnavnene er denormaliserte snapshots på den. Navn på roller, pakker og ressurser slås opp per side, og bare med `enrich=true`.

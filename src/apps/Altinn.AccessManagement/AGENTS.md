# AGENTS.md — Altinn.AccessManagement

Administration of rights and delegations: who may act on behalf of whom, for which resource. Thirteen source projects and seven runnable test projects, so orienting yourself costs more here than anywhere else in the repository. Repo-wide rules are in the root [AGENTS.md](../../../AGENTS.md).

## Commands

```bash
dotnet build src/apps/Altinn.AccessManagement/Altinn.AccessManagement.slnx
dotnet test src/apps/Altinn.AccessManagement/Altinn.AccessManagement.slnx -- --filter-trait "Category=Unit"
dotnet run --project src/apps/Altinn.AccessManagement/src/Altinn.AccessManagement -- --RunInitOnly=true   # once per fresh database: EF migrations and static data
dotnet run --project src/apps/Altinn.AccessManagement/src/Altinn.AccessManagement
```

Uses the `authorizationdb` database with the roles `platform_authorization` and `platform_authorization_admin`. Local setup is in the [repository README](../../../README.md#local-development-environment).

## Where things live

Six API surfaces, each a project of its own, so the first question for a change is which audience it serves:

| Surface | Audience |
| --- | --- |
| `Api.Enduser` | The citizen and business user, seven controllers, the largest surface |
| `Api.ServiceOwner` | Service owners |
| `Api.Maskinporten` | Machine-to-machine clients |
| `Api.Enterprise` | Enterprise integrations |
| `Api.Internal` | Internal platform callers |
| `Api.Metadata` | Metadata and lookups |

Behind them: `Core` and `AccessMgmt.Core` for domain logic, `Persistence` and `AccessMgmt.PersistenceEF` for storage, `Integration` for outbound calls, and `AppHost` in the solution.

Decisions for this vertical are in [`docs/adr/`](docs/adr/README.md). Read [ADR-0001](docs/adr/0001-ef-core-persistence.md) before adding persistence, a migration or Core-layer code, and [ADR-0002](docs/adr/0002-init-run-under-lease.md) before changing what runs at startup or in the init run, migrations and seed data included.

## Landmines

- **There are two naming families, both live, and `Altinn.AccessMgmt.*` is the new one.** `Altinn.AccessManagement.Core` sits beside `Altinn.AccessMgmt.Core`, and `Altinn.AccessManagement.Persistence` beside `Altinn.AccessMgmt.PersistenceEF`; the host references both persistence projects (`Altinn.AccessManagement.csproj`, lines 45 and 46). New persistence goes in `Altinn.AccessMgmt.PersistenceEF`, and new Core-layer code in `Altinn.AccessMgmt.Core`. Code still in the `Altinn.AccessManagement.*` projects is maintained there until it is migrated in large chunks. Recorded as decision 6 in [ADR-0001](docs/adr/0001-ef-core-persistence.md).
- **One test project's folder and project names differ.** The folder is `test/AccessMgmt.Tests` and the project inside it is `Altinn.AccessManagement.Tests.csproj`. The seven other test projects match. So `dotnet test .../test/Altinn.AccessManagement.Tests` fails and `dotnet test .../test/AccessMgmt.Tests` works.
- **Services cache in `HybridCache`, not `IMemoryCache`** (the exceptions are the failed-lookup counter in `UserProfileLookupService` and the SQL-hash tracing cache). Values are serialized even in memory, so a hit returns a copy, a `SortedDictionary` loses its comparer, and a type that does not round-trip breaks only on the second read; `ContextRetrievalServiceCacheTest` and `CacheSerializationTest` have a round-trip case per cached type, add yours. A `null` from a client is not cached where the old code did not cache it (`HybridCacheExtensions.GetOrFetchAsync`); the key-role and user-party lists cache what the client returns, an empty list on failure, as before. The whole-registry list and the package search lists are memory-only in a sealed `[ImmutableObject(true)]` wrapper (tt02: 10 MB serialized) and a hit returns the same instance. Entries carry a tag per data family; `ResourceSyncService` drops `resource` and `package` after a run that wrote rows.
- **New database ids are UUID v7 (`Guid.CreateVersion7()`)**, including the ids of new `ConstantDefinition`s, since those are seeded into the database. Keep `Guid.NewGuid()` for tokens, nonces and `jti`. Most existing `ConstantDefinition` ids are v4: don't change them, they are stored in every environment's database and referenced by assignments and delegations.

_More belongs here._ This is the section that pays for itself, and it can only come from people who know why the code is the way it is.

## Test gotchas

- **A missing container runtime fails this vertical's integration tests, it does not skip them.** `PostgresTestEngine` records a `SkipReason`, but `ApiFixture` and `EFPostgresFactory` surface it during fixture initialisation, where xUnit v3 reports a skip as a fixture-init *failure*. So a red integration lane here may mean nothing worse than Docker being off. Converting these to the per-test-skip pattern is tracked separately; see [`docs/testing/FIXTURES.md`](../../../docs/testing/FIXTURES.md).
- Shared helpers and test data live in `test/Altinn.AccessManagement.TestUtils`, which sets `IsTestProject=false` and is a library rather than a runnable test project.
- `test/AccessMgmt.Tests` is by far the largest test project; the API-specific projects cover their own surface.
- `test/Bruno` holds API tests, which do not run as part of `dotnet test`. Save `.bru` files without a BOM: the Bruno CLI cannot parse one that has a BOM, and a single such file stops the whole post-deployment run in Azure DevOps.
- **That run executes every folder under `test/Bruno/AccessMgmt/test`, in whichever environment it targets, TT02 included.** A suite for routes behind a feature flag that is off somewhere needs a guard: `ActivityLog/folder.bru` skips its requests on TT02 with `bru.runner.skipRequest()`. Pass values between requests, such as request ids, with `bru.setVar` and `bru.getVar`, not `bru.setEnvVar`: Bruno saves environment variables into `environments/*.bru`, which leaves local changes after every run. `environments/*.bru` holds settings only.
- **Folders under `test/Bruno/AccessMgmt/shared` never run in CI, but some tests depend on the data they create in AT22 and TT02**, in both this collection and the Authorization one. A request there that deletes setup data breaks those tests for everyone until someone restores it ([#4853](https://github.com/Altinn/altinn-auth/issues/4853)). Before adding a delete to a `Prep_*` folder, check that no test under `test/` in either collection needs what it removes.
- **A change to response bodies updates the Bruno assertions in the same PR.** That covers DTOs, error descriptors and package bumps such as ServiceDefaults or ProblemDetails. No GitHub workflow runs Bruno, so CI stays green and the post-deployment run is the first to fail. Grep `test/Bruno` for the fields that changed.
- Every test needs `[UnitTest]` or `[IntegrationTest]` or the run fails. See the root file.

## Known tech debt

Moving the remaining code out of the older `Altinn.AccessManagement.*` projects, starting with delegations ([#3654](https://github.com/Altinn/altinn-auth/issues/3654)). Whether `AppHost` is in use, and how it relates to the Aspire work in [#4051](https://github.com/Altinn/altinn-auth/issues/4051), is also unresolved.

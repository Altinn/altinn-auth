import { getActivityLogAccessKind } from './activityLogUtils';
import type {
  ActivityLogAccessKind,
  ActivityLogDirection,
  ActivityLogDto,
  ActivityLogFilterValueDto,
  ActivityTypeDto,
} from './types';
import type { ActivityLogValueFilter } from './useActivityLogQueryState';

/**
 * Sample activity log data for Storybook and the tests: the Maskinporten log, the connections log
 * and the request log of Fysioterapeutene AS. `getSampleActivityLog` plays the part of the area endpoints.
 */

type Party = ActivityLogFilterValueDto;

export const sampleReportee: Party = { id: 'fysioterapeutene-as', name: 'Fysioterapeutene AS' };
const liseLarsen: Party = { id: 'lise-larsen-as', name: 'Lise Larsen AS' };
const fysioPartner: Party = { id: 'fysio-partner-as', name: 'Fysio Partner AS' };
const skatteetaten: Party = { id: 'skatteetaten', name: 'Skatteetaten' };
const regnskapsbyraaet: Party = { id: 'regnskapsbyraaet-as', name: 'Regnskapsbyrået AS' };
const helle: Party = { id: 'helle-hovedadmin', name: 'Helle Hovedadmin' };
const kari: Party = { id: 'kari-tilgangsstyrer', name: 'Kari Tilgangsstyrer' };
const ola: Party = { id: 'ola-nordmann', name: 'Ola Nordmann' };
const petter: Party = { id: 'petter-partner', name: 'Petter Partner' };

let nextId = 1;

const entry = (
  when: string,
  from: Party,
  to: Party,
  fields: Partial<ActivityLogDto> & Pick<ActivityLogDto, 'trigger'>,
): ActivityLogDto => {
  const id = nextId++;
  return {
    id: String(id),
    itemId: `item-${id}`,
    type: 'Assignment',
    when,
    byId: helle.id,
    byName: helle.name,
    fromId: from.id,
    fromName: from.name,
    toId: to.id,
    toName: to.name,
    roleName: 'Leverandør',
    ...fields,
  };
};

const scope = (when: string, trigger: ActivityLogDto['trigger'], name: string, to = liseLarsen) =>
  entry(when, sampleReportee, to, {
    subtype: 'Resource',
    trigger,
    resourceId: name,
    resourceName: name,
  });

export const sampleActivityLogEntries: ActivityLogDto[] = [
  scope('2025-01-15T11:15:00', 'Created', 'altinn:supertjenesten:read'),
  scope('2025-01-15T11:10:00', 'Deleted', 'altinn:supertjenesten:read'),
  scope('2025-02-23T14:15:00', 'Created', 'altinn:starbucks:read'),
  scope('2024-11-20T11:15:00', 'Created', 'altinn:pensjon:read'),
  scope('2024-09-09T11:58:00', 'Deleted', 'altinn:lonn:read'),
  scope('2024-01-15T12:30:00', 'Created', 'altinn:lonn:read', fysioPartner),
  scope('2024-01-15T12:15:00', 'Created', 'altinn:supertjenesten:read', fysioPartner),
  entry('2024-01-15T12:14:00', sampleReportee, fysioPartner, {
    trigger: 'Created',
    byId: kari.id,
    byName: kari.name,
  }),
  scope('2024-01-15T12:00:00', 'Created', 'altinn:supertjenesten:write'),
  entry('2024-03-02T09:00:00', skatteetaten, sampleReportee, {
    subtype: 'Resource',
    trigger: 'Created',
    resourceName: 'skatteetaten:arbeidsgiver:read',
    byId: ola.id,
    byName: ola.name,
  }),
];

const rettighetshaver = { roleId: 'rettighetshaver', roleName: 'Rettighetshaver' };

/** An entry in the connections log, given by the reportee unless `from` is set. */
const connection = (
  when: string,
  to: Party,
  fields: Partial<ActivityLogDto> & Pick<ActivityLogDto, 'trigger'>,
  from = sampleReportee,
) => entry(when, from, to, { ...rettighetshaver, ...fields });

const packageFields = (name: string) => ({
  subtype: 'Package' as const,
  packageId: name.toLowerCase(),
  packageName: name,
});
const resourceFields = (name: string) => ({
  subtype: 'Resource' as const,
  resourceId: name.toLowerCase().replace(/ /g, '-'),
  resourceName: name,
});

/** The connections log: packages, services, instances and roles, and a client delegation. */
export const sampleConnectionsActivityLogEntries: ActivityLogDto[] = [
  connection('2025-03-10T09:30:00', liseLarsen, { trigger: 'Created', ...packageFields('Lønn') }),
  connection('2025-03-10T09:29:00', liseLarsen, { trigger: 'Created', subtype: null }),
  connection('2025-03-01T16:00:00', ola, {
    trigger: 'Deleted',
    ...resourceFields('Søknad om tilskudd'),
    subtype: 'Instance',
    byId: kari.id,
    byName: kari.name,
  }),
  connection('2025-02-25T10:00:00', ola, {
    trigger: 'Updated',
    ...resourceFields('Søknad om tilskudd'),
    subtype: 'Instance',
  }),
  connection('2025-02-21T08:45:00', ola, {
    trigger: 'Created',
    ...resourceFields('Søknad om tilskudd'),
    subtype: 'Instance',
    byId: kari.id,
    byName: kari.name,
  }),
  connection('2025-02-20T13:05:00', ola, {
    trigger: 'Created',
    ...resourceFields('Skattemelding for næringsdrivende'),
  }),
  connection('2025-01-12T15:20:00', fysioPartner, {
    trigger: 'Deleted',
    ...packageFields('Regnskap'),
    byId: kari.id,
    byName: kari.name,
  }),
  connection('2024-12-15T14:30:00', fysioPartner, {
    type: 'Delegation',
    trigger: 'Deleted',
    ...packageFields('Regnskap'),
    viaId: regnskapsbyraaet.id,
    viaName: regnskapsbyraaet.name,
    roleId: 'regnskapsforer',
    roleName: 'Regnskapsfører',
    byId: petter.id,
    byName: petter.name,
  }),
  connection('2024-11-05T11:01:00', fysioPartner, {
    type: 'Delegation',
    trigger: 'Created',
    ...packageFields('Regnskap'),
    viaId: regnskapsbyraaet.id,
    viaName: regnskapsbyraaet.name,
    roleId: 'regnskapsforer',
    roleName: 'Regnskapsfører',
    byId: petter.id,
    byName: petter.name,
  }),
  connection(
    '2025-01-20T12:00:00',
    sampleReportee,
    { trigger: 'Created', ...packageFields('Skatt næring'), byId: ola.id, byName: ola.name },
    skatteetaten,
  ),
  connection(
    '2024-06-01T00:00:00',
    sampleReportee,
    {
      trigger: 'Created',
      subtype: null,
      roleId: 'daglig-leder',
      roleName: 'Daglig leder',
      byId: null,
      byName: null,
    },
    liseLarsen,
  ),
];

/** What `GET connections/activitylog/filter/fields` returns, lower-cased. */
export const sampleConnectionsFilterFields = [
  'from',
  'to',
  'via',
  'by',
  'role',
  'package',
  'resource',
  'source',
  'activitytype',
];

const sampleType = (
  id: string,
  type: ActivityTypeDto['type'],
  subtype: ActivityTypeDto['subtype'],
  trigger: ActivityTypeDto['trigger'],
  name: string,
  status: ActivityTypeDto['status'] = null,
): ActivityTypeDto => ({ id, type, subtype, trigger, status, name, description: '' });

/**
 * An entry in the request log, sent by the reportee unless `from` is set. `from` is the party
 * asking and `to` the party being asked, which is the opposite of the access the request leads to.
 */
const request = (
  when: string,
  to: Party,
  fields: Partial<ActivityLogDto> & Pick<ActivityLogDto, 'trigger'>,
  from = sampleReportee,
) => entry(when, from, to, { type: 'Request', ...rettighetshaver, ...fields });

/** The request log: requests the reportee sent and received, for packages and single services. */
export const sampleRequestActivityLogEntries: ActivityLogDto[] = [
  request('2025-04-03T10:15:00', skatteetaten, {
    trigger: 'Updated',
    status: 'Approved',
    ...packageFields('Skatt næring'),
    byId: ola.id,
    byName: ola.name,
  }),
  request('2025-04-02T09:00:00', skatteetaten, {
    trigger: 'Created',
    status: 'Pending',
    ...packageFields('Skatt næring'),
  }),
  request('2025-04-02T08:59:00', skatteetaten, { trigger: 'Created', subtype: null }),
  request('2025-03-20T14:00:00', regnskapsbyraaet, {
    trigger: 'Updated',
    status: 'Rejected',
    ...resourceFields('A-melding'),
    byId: petter.id,
    byName: petter.name,
  }),
  request('2025-03-19T12:30:00', regnskapsbyraaet, {
    trigger: 'RightsChanged',
    status: 'Pending',
    ...resourceFields('A-melding'),
    byId: kari.id,
    byName: kari.name,
  }),
  request('2025-03-18T12:00:00', regnskapsbyraaet, {
    trigger: 'Updated',
    status: 'Pending',
    ...resourceFields('A-melding'),
    byId: kari.id,
    byName: kari.name,
  }),
  request('2025-03-18T11:45:00', regnskapsbyraaet, {
    trigger: 'Created',
    status: 'Draft',
    ...resourceFields('A-melding'),
    byId: kari.id,
    byName: kari.name,
  }),
  request('2025-02-10T16:20:00', liseLarsen, {
    trigger: 'Updated',
    status: 'Withdrawn',
    ...packageFields('Lønn'),
  }),
  request('2025-02-08T10:00:00', liseLarsen, {
    trigger: 'Created',
    status: 'Pending',
    ...packageFields('Lønn'),
  }),
  request(
    '2025-04-01T13:00:00',
    sampleReportee,
    {
      trigger: 'Updated',
      status: 'ApprovedWithAdjustments',
      ...resourceFields('Skattemelding for næringsdrivende'),
    },
    ola,
  ),
  request(
    '2025-03-30T08:00:00',
    sampleReportee,
    {
      trigger: 'Created',
      status: 'Pending',
      ...resourceFields('Skattemelding for næringsdrivende'),
      byId: ola.id,
      byName: ola.name,
    },
    ola,
  ),
  request(
    '2025-01-07T09:40:00',
    sampleReportee,
    {
      trigger: 'Deleted',
      status: 'Pending',
      ...packageFields('Regnskap'),
      byId: null,
      byName: null,
    },
    fysioPartner,
  ),
];

/** What `GET request/activitylog/filter/fields` returns, lower-cased. */
export const sampleRequestFilterFields = ['from', 'to', 'by', 'package', 'resource'];

/** What `GET request/activitylog/types` returns: a selection of the area's catalog entries. */
export const sampleRequestActivityTypes: ActivityTypeDto[] = [
  sampleType('request-created', 'Request', null, 'Created', 'Forespørsel opprettet'),
  sampleType('request-deleted', 'Request', null, 'Deleted', 'Forespørsel fjernet'),
  sampleType(
    'request-package-sent',
    'Request',
    'Package',
    'Created',
    'Forespørsel om tilgangspakke sendt',
    'Pending',
  ),
  sampleType(
    'request-package-approved',
    'Request',
    'Package',
    'Updated',
    'Forespørsel om tilgangspakke godkjent',
    'Approved',
  ),
  sampleType(
    'request-resource-sent',
    'Request',
    'Resource',
    'Created',
    'Forespørsel om enkelttjeneste sendt',
    'Pending',
  ),
  sampleType(
    'request-resource-rights-changed',
    'Request',
    'Resource',
    'RightsChanged',
    'Forespørsel om enkelttjeneste endret',
  ),
];

/** What `GET connections/activitylog/types` returns: the catalog entries of the area. */
export const sampleConnectionsActivityTypes: ActivityTypeDto[] = [
  sampleType('assignment-created', 'Assignment', null, 'Created', 'Rolletildeling opprettet'),
  sampleType('assignment-deleted', 'Assignment', null, 'Deleted', 'Rolletildeling fjernet'),
  sampleType('package-created', 'Assignment', 'Package', 'Created', 'Tilgangspakke tildelt'),
  sampleType('package-deleted', 'Assignment', 'Package', 'Deleted', 'Tilgangspakke fjernet'),
  sampleType('resource-created', 'Assignment', 'Resource', 'Created', 'Enkelttjeneste tildelt'),
  sampleType('resource-deleted', 'Assignment', 'Resource', 'Deleted', 'Enkelttjeneste fjernet'),
  sampleType('instance-created', 'Assignment', 'Instance', 'Created', 'Instanstilgang tildelt'),
  sampleType('instance-updated', 'Assignment', 'Instance', 'Updated', 'Instanstilgang flyttet'),
  sampleType('instance-deleted', 'Assignment', 'Instance', 'Deleted', 'Instanstilgang fjernet'),
  sampleType('delegation-created', 'Delegation', null, 'Created', 'Klientdelegering opprettet'),
  sampleType('delegation-deleted', 'Delegation', null, 'Deleted', 'Klientdelegering fjernet'),
  sampleType(
    'delegated-package-created',
    'Delegation',
    'Package',
    'Created',
    'Tilgangspakke delegert',
  ),
  sampleType(
    'delegated-package-deleted',
    'Delegation',
    'Package',
    'Deleted',
    'Delegert tilgangspakke fjernet',
  ),
];

export interface SampleActivityLogQuery {
  direction: ActivityLogDirection;
  /** The value filters on the tab, from `getActivityLogValueFilters(sampleFilterFields, direction)`. */
  valueFilters: ActivityLogValueFilter[];
  /** The ids chosen in each value filter, by filter name; empty or missing shows all. */
  selectedIdsByName: Record<string, string[]>;
  /** The kinds of access chosen; empty or missing shows all, as `typeId` does on the API. */
  accessKinds?: ActivityLogAccessKind[];
  /** The picker being searched and its term, narrowing that picker's options as `term` does. */
  search?: { name: string; term: string };
  /** ISO 8601 bounds on when the event happened. */
  after?: string;
  before?: string;
  /** 0-based; pages 0..pageNo are returned, like the paged list the tab accumulates. */
  pageNo: number;
  pageSize: number;
}

export interface SampleActivityLog {
  /** What `GET maskinporten/activitylog` would return for the direction, filter and pages so far. */
  entries: ActivityLogDto[];
  /** What `GET maskinporten/activitylog/filter/{field}` would return for each value filter, by name. */
  optionsByName: Record<string, ActivityLogFilterValueDto[]>;
  hasMore: boolean;
}

/** What `GET maskinporten/activitylog/filter/fields` returns for the area, lower-cased. */
export const sampleFilterFields = ['from', 'to', 'by', 'resource', 'source', 'activitytype'];

/** The (id, name) of the entry's value for a lookup field, when it has one. */
const fieldValue = (
  item: ActivityLogDto,
  field: string,
): [string, string | null | undefined] | undefined => {
  switch (field) {
    case 'to':
      return item.toId ? [item.toId, item.toName] : undefined;
    case 'from':
      return item.fromId ? [item.fromId, item.fromName] : undefined;
    case 'via':
      return item.viaId ? [item.viaId, item.viaName] : undefined;
    case 'by':
      return item.byId ? [item.byId, item.byName] : undefined;
    case 'role':
      return item.roleId ? [item.roleId, item.roleName] : undefined;
    case 'package':
      return item.packageId ? [item.packageId, item.packageName] : undefined;
    case 'resource':
      return item.resourceId ? [item.resourceId, item.resourceName] : undefined;
    case 'source':
      return item.sourceId ? [item.sourceId, item.sourceName] : undefined;
    default:
      return undefined;
  }
};

const distinctParties = (pairs: [string, string | null | undefined][], term = ''): Party[] =>
  [
    ...new Map<string, Party>(pairs.map(([id, name]) => [id, { id, name: name ?? '' }])).values(),
  ].filter((party) => party.name.toLowerCase().includes(term.trim().toLowerCase()));

const inPeriod = (item: ActivityLogDto, after?: string, before?: string) => {
  const when = new Date(item.when).getTime();
  return (
    (!after || when >= new Date(after).getTime()) && (!before || when <= new Date(before).getTime())
  );
};

const ofKind = (item: ActivityLogDto, kinds: ActivityLogAccessKind[] = []) => {
  const kind = getActivityLogAccessKind(item);
  return kinds.length === 0 || (kind !== undefined && kinds.includes(kind));
};

/** Plays the part of the area endpoints: filters by direction, the filters and period, and pages the result. */
export const getSampleActivityLog = (
  {
    direction,
    valueFilters,
    selectedIdsByName,
    accessKinds,
    search,
    after,
    before,
    pageNo,
    pageSize,
  }: SampleActivityLogQuery,
  entries: ActivityLogDto[] = sampleActivityLogEntries,
): SampleActivityLog => {
  const inDirection = entries
    .filter((item) => (direction === 'from' ? item.fromId : item.toId) === sampleReportee.id)
    .sort((a, b) => b.when.localeCompare(a.when));
  const optionsByName = Object.fromEntries(
    valueFilters.map((filter) => [
      filter.name,
      distinctParties(
        inDirection.flatMap((item) => {
          const value = fieldValue(item, filter.field);
          return value ? [value] : [];
        }),
        search?.name === filter.name ? search.term : '',
      ),
    ]),
  );
  const filtered = inDirection.filter(
    (item) =>
      valueFilters.every((filter) => {
        const selected = selectedIdsByName[filter.name] ?? [];
        return (
          selected.length === 0 || selected.includes(fieldValue(item, filter.field)?.[0] ?? '')
        );
      }) &&
      ofKind(item, accessKinds) &&
      inPeriod(item, after, before),
  );
  const visible = filtered.slice(0, (pageNo + 1) * pageSize);

  return { entries: visible, optionsByName, hasMore: visible.length < filtered.length };
};

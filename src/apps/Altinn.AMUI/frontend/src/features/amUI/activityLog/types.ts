/** The API areas, in the order they are shown as tabs. */
export const activityLogAreas = ['connections', 'request', 'maskinporten'] as const;

export type ActivityLogArea = (typeof activityLogAreas)[number];

/**
 * The areas whose log mixes several kinds of access (packages, services, instances and roles), so
 * that the kind can be chosen as a filter. The Maskinporten log holds scopes only.
 */
export const activityLogAreasWithAccessKindFilter: readonly ActivityLogArea[] = [
  'connections',
  'request',
];

/**
 * `from`: access given by the reportee. `to`: access received by the reportee. In the "request" area
 * the sides are those of the request, not of the access it asks for: `from` is the requests the
 * reportee sent, `to` the requests it received.
 */
export type ActivityLogDirection = 'from' | 'to';

/**
 * Who the log is shown for: an organisation, the logged-in user, or another person the user acts
 * for.
 */
export type ActivityLogReporteeKind = 'organization' | 'me' | 'person';

export type ActivityLogType = 'Assignment' | 'Delegation' | 'Request';

export type ActivityLogSubtype = 'Package' | 'Resource' | 'Instance';

/** `RightsChanged`: the sender changed which rights a request for a single service is for. */
export type ActivityLogTrigger = 'Created' | 'Updated' | 'Deleted' | 'RightsChanged';

/** The status a request had after the event (the API's `RequestStatusV2`). */
export type ActivityLogRequestStatus =
  'None' | 'Draft' | 'Pending' | 'Approved' | 'Rejected' | 'Withdrawn' | 'ApprovedWithAdjustments';

/**
 * The kinds of access an entry can concern, in the order the access kind filter offers them: the
 * child record categories, and the role for the main record of an assignment.
 */
export const activityLogAccessKinds = ['package', 'resource', 'instance', 'role'] as const;

export type ActivityLogAccessKind = (typeof activityLogAccessKinds)[number];

export const isActivityLogAccessKind = (value: unknown): value is ActivityLogAccessKind =>
  activityLogAccessKinds.includes(value as ActivityLogAccessKind);

/**
 * One entry in the activity log: the fields of the API's `ActivityLogDto` that the frontend reads.
 * Names are snapshots taken when the event happened.
 */
export interface ActivityLogDto {
  id: string;
  type: ActivityLogType;
  /** The child record category, or null when the entry describes the main record itself. */
  subtype?: ActivityLogSubtype | null;
  trigger: ActivityLogTrigger;
  /** The status the request got, on the package and service entries of a request; else null. */
  status?: ActivityLogRequestStatus | null;
  /** ISO 8601 timestamp of when the event happened. */
  when: string;
  byId?: string | null;
  byName?: string | null;
  sourceId?: string | null;
  sourceName?: string | null;
  fromId?: string | null;
  fromName?: string | null;
  toId?: string | null;
  toName?: string | null;
  /** The facilitator of a delegation: the party that passed the access on. */
  viaId?: string | null;
  viaName?: string | null;
  roleId?: string | null;
  roleName?: string | null;
  packageId?: string | null;
  packageName?: string | null;
  resourceId?: string | null;
  resourceName?: string | null;
  itemId: string;
  /** The activity type catalog entry for the event */
  activityTypeId?: string | null;
}

/**
 * A catalog entry from `GET {area}/types` (`ActivityTypeDto`): one combination of type, subtype,
 * trigger and status, named in the user's language by the API.
 */
export interface ActivityTypeDto {
  id: string;
  type: ActivityLogType;
  subtype?: ActivityLogSubtype | null;
  trigger: ActivityLogTrigger;
  /** The request status, or null when the entry matches any status. */
  status?: string | null;
  name: string;
  description: string;
}

/** A value from `GET {area}/filter/{field}` (`ActivityLogFilterValueDto`). */
export interface ActivityLogFilterValueDto {
  id: string;
  name: string;
}

/** The paginated envelope of the list endpoints. `links.next` is present only when more entries exist. */
export interface PaginatedResult<T> {
  data: T[];
  links: {
    next?: string | null;
  };
}

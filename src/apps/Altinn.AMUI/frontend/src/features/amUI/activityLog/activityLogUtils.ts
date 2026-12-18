import type { TFunction } from 'i18next';
import type { Color, LanguageCode } from '@altinn/altinn-components';

import { formatDateToNorwegianWithMonthName } from '@/resources/utils/dateUtils';

import type {
  ActivityLogAccessKind,
  ActivityLogArea,
  ActivityLogDirection,
  ActivityLogDto,
  ActivityLogFilterValueDto,
} from './types';

type TranslateFunction = TFunction<'translation', undefined>;

const EVENTS_KEY = 'activity_log_page.events';
const OBJECT_KEY = 'activity_log_page.object';
const TRIGGER_KEY = 'activity_log_page.trigger';

const localeByLanguage: Record<LanguageCode, string> = {
  nb: 'nb-NO',
  nn: 'nn-NO',
  en: 'en-GB',
};

/** The BCP 47 locale to format dates with for the current UI language. */
export const getActivityLogLocale = (language: LanguageCode): string =>
  localeByLanguage[language] ?? localeByLanguage.nb;

export const formatActivityLogTimestamp = (
  timestamp: string,
  t: TranslateFunction,
  locale = localeByLanguage.nb,
): string => {
  const date = new Date(timestamp);
  if (isNaN(date.getTime())) {
    return timestamp;
  }
  return t('activity_log_page.timestamp', {
    date: formatDateToNorwegianWithMonthName(timestamp, locale),
    time: date.toLocaleTimeString(locale, { hour: '2-digit', minute: '2-digit' }),
  });
};

/**
 * Blue for access given, red for access taken away, neutral for the rest. A request gives access
 * when it is approved, and is red when it is rejected or removed.
 */
export const getActivityLogColor = (entry: ActivityLogDto): Color => {
  if (entry.type === 'Request') {
    switch (entry.status) {
      case 'Approved':
      case 'ApprovedWithAdjustments':
        return 'company';
      case 'Rejected':
        return 'danger';
      default:
        return entry.trigger === 'Deleted' ? 'danger' : 'neutral';
    }
  }
  switch (entry.trigger) {
    case 'Created':
      return 'company';
    case 'Deleted':
      return 'danger';
    default:
      return 'neutral';
  }
};

/**
 * The other party in the entry: the receiver when the reportee gave access, the giver when it
 * received. For a request, the party that was asked when the reportee sent it, else the sender.
 */
export const getActivityLogCounterpart = (
  entry: ActivityLogDto,
  direction: ActivityLogDirection,
): ActivityLogFilterValueDto | undefined => {
  const id = direction === 'from' ? entry.toId : entry.fromId;
  const name = direction === 'from' ? entry.toName : entry.fromName;
  return id && name ? { id, name } : undefined;
};

/**
 * The kind of access an entry, or a catalog entry, concerns: the child record category, or the
 * role for the main record of an assignment. The main record of a delegation links a client to an
 * agent through a facilitator and is not an access of its own, so it has no kind.
 */
export const getActivityLogAccessKind = ({
  type,
  subtype,
}: Pick<ActivityLogDto, 'type' | 'subtype'>): ActivityLogAccessKind | undefined => {
  switch (subtype) {
    case 'Package':
      return 'package';
    case 'Resource':
      return 'resource';
    case 'Instance':
      return 'instance';
    case null:
    case undefined:
      return type === 'Assignment' ? 'role' : undefined;
    default:
      // A subtype this version does not know is not a role.
      return undefined;
  }
};

/** What the area calls its resources: scopes in the Maskinporten log, single services elsewhere. */
export const getActivityLogResourceTerm = (area: ActivityLogArea): 'scope' | 'resource' =>
  area === 'maskinporten' ? 'scope' : 'resource';

/**
 * The thing the entry concerns, as a translated label: the scope or service for resource entries,
 * the package for package entries, the instance's service for instance entries, else the role.
 */
export const getActivityLogObjectLabel = (
  entry: ActivityLogDto,
  area: ActivityLogArea,
  t: TranslateFunction,
): string => {
  switch (getActivityLogAccessKind(entry)) {
    case 'resource':
      return t(`${OBJECT_KEY}.${getActivityLogResourceTerm(area)}`, {
        name: entry.resourceName ?? '',
      });
    case 'package':
      return t(`${OBJECT_KEY}.package`, { name: entry.packageName ?? '' });
    case 'instance':
      return t(`${OBJECT_KEY}.instance`, { name: entry.resourceName ?? '' });
    case 'role':
      return entry.roleName
        ? t(`${OBJECT_KEY}.role`, { name: entry.roleName })
        : t(`${OBJECT_KEY}.access`);
    default:
      return t(`${OBJECT_KEY}.access`);
  }
};

export const getActivityLogFilterOptions = (
  values: ActivityLogFilterValueDto[],
): ActivityLogFilterValueDto[] => {
  const namesById = new Map<string, string[]>();
  for (const value of values) {
    const names = namesById.get(value.id) ?? [];
    if (!names.includes(value.name)) {
      names.push(value.name);
    }
    namesById.set(value.id, names);
  }
  return [...namesById].map(([id, names]) => ({ id, name: names.join(' / ') }));
};

/** The active-filter chip text: the prefix alone, or the prefix followed by the names of the selected options. */
export const getActivityLogFilterLabel = (
  prefix: string,
  selectedIds: (string | number)[] | undefined,
  options: ActivityLogFilterValueDto[],
): string => {
  const names = (selectedIds ?? [])
    .map((id) => options.find((option) => option.id === String(id))?.name)
    .filter(Boolean);
  return names.length > 0 ? `${prefix}: ${names.join(', ')}` : prefix;
};

interface GetActivityLogDateFilterLabelParams {
  prefix: string;
  /** The first day of the period, YYYY-MM-DD. */
  fromDate?: string;
  /** The last day of the period, YYYY-MM-DD. */
  toDate?: string;
  locale: string;
  t: TranslateFunction;
}

/** The start of the day the date picker chose (YYYY-MM-DD), in the user's time zone. */
export const parseActivityLogPickerDate = (date: string | undefined): Date | undefined => {
  if (!date) {
    return undefined;
  }
  const parsed = new Date(`${date}T00:00:00`);
  return isNaN(parsed.getTime()) ? undefined : parsed;
};

/** The date filter chip text: the prefix alone, or the prefix followed by the chosen period. */
export const getActivityLogDateFilterLabel = ({
  prefix,
  fromDate,
  toDate,
  locale,
  t,
}: GetActivityLogDateFilterLabelParams): string => {
  const format = new Intl.DateTimeFormat(locale, {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  });
  const from = parseActivityLogPickerDate(fromDate);
  const to = parseActivityLogPickerDate(toDate);
  if (from && to) {
    return `${prefix}: ${format.formatRange(from, to)}`;
  }
  if (from) {
    return `${prefix}: ${t('activity_log_page.filter_date_from', { date: format.format(from) })}`;
  }
  if (to) {
    return `${prefix}: ${t('activity_log_page.filter_date_to', { date: format.format(to) })}`;
  }
  return prefix;
};

/** The translation key for the entry's event: `events.<type>.<trigger>`. */
export const getActivityLogEventKey = (entry: ActivityLogDto): string =>
  `${EVENTS_KEY}.${entry.type.toLowerCase()}.${entry.trigger.toLowerCase()}`;

/**
 * The translation key for the entry's event at the status a request got in the format of:
 * `events.<type>.<trigger>.<status>`.
 */
export const getActivityLogStatusEventKey = (entry: ActivityLogDto): string | undefined =>
  entry.status ? `${getActivityLogEventKey(entry)}.${entry.status.toLowerCase()}` : undefined;

interface ActivityLogSentence {
  /** Key of the sentence describing what happened. */
  key: string;
  /** Key of the sentence naming who performed the change, when it is known. */
  byKey?: string;
  values: {
    reportee: string;
    counterpart: string;
    object: string;
    /** The facilitator of a delegation, named in the delegation sentences. */
    via: string;
    by: string;
    typeName: string;
  };
}

interface GetActivityLogSentenceParams {
  entry: ActivityLogDto;
  area: ActivityLogArea;
  direction: ActivityLogDirection;
  /** Display name of the reportee the log is shown for. */
  reporteeName: string;
  t: TranslateFunction;
  /** Whether a translation key exists, normally `i18n.exists`. */
  exists: (key: string) => boolean;
}

/** Resolves the sentence that describes an entry from the reportee's point of view. */
export const getActivityLogSentence = ({
  entry,
  area,
  direction,
  reporteeName,
  t,
  exists,
}: GetActivityLogSentenceParams): ActivityLogSentence => {
  const candidateKey = getActivityLogEventKey(entry);
  // The most specific sentence there is: for the status, else for the trigger, else the fallback.
  const eventKey =
    [getActivityLogStatusEventKey(entry), candidateKey].find(
      (key) => key !== undefined && exists(`${key}.${direction}`),
    ) ?? `${EVENTS_KEY}.fallback`;
  const byKey = `${eventKey}.by`;
  // The delegation sentences name the facilitator. Without one, the assignment sentence says the
  // same thing without the via clause.
  const withoutViaKey = `${EVENTS_KEY}.assignment.${entry.trigger.toLowerCase()}`;
  const sentenceKey =
    entry.type === 'Delegation' &&
    !entry.viaName &&
    eventKey === candidateKey &&
    exists(`${withoutViaKey}.${direction}`)
      ? withoutViaKey
      : eventKey;

  return {
    key: `${sentenceKey}.${direction}`,
    byKey: entry.byName && exists(byKey) ? byKey : undefined,
    values: {
      reportee: reporteeName,
      counterpart: getActivityLogCounterpart(entry, direction)?.name ?? '',
      object: getActivityLogObjectLabel(entry, area, t),
      via: entry.viaName ?? '',
      by: entry.byName ?? '',
      typeName: t(`${TRIGGER_KEY}.${entry.trigger.toLowerCase()}`),
    },
  };
};

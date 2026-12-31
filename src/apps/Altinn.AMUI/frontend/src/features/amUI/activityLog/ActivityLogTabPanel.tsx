import React, { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import {
  DsAlert,
  DsParagraph,
  FieldsetBase,
  type FilterProps,
  type FilterState,
  RadioOptions,
  SelectDateFilter,
  Toolbar,
} from '@altinn/altinn-components';
import { CalendarIcon } from '@navikt/aksel-icons';

import { StatusMessageForScreenReader } from '@/components/StatusMessageForScreenReader/StatusMessageForScreenReader';
import { useLanguageCode } from '@/resources/hooks/useLanguageCode';

import type {
  ActivityLogAccessKind,
  ActivityLogArea,
  ActivityLogDirection,
  ActivityLogDto,
  ActivityLogFilterValueDto,
  ActivityLogReporteeKind,
} from './types';
import {
  ACTIVITY_LOG_ACCESS_KIND_FILTER,
  ACTIVITY_LOG_DATE_FILTER,
  ACTIVITY_LOG_PARTY_FILTER,
} from './useActivityLogQueryState';
import {
  getActivityLogDateFilterLabel,
  getActivityLogLocale,
  getActivityLogFilterLabel,
  getActivityLogFilterOptions,
  getActivityLogResourceTerm,
} from './activityLogUtils';
import { ActivityLogTimeline } from './ActivityLogTimeline';
import classes from './ActivityLogTabPanel.module.css';

/** One value filter to offer: a searchable picker over the (id, name) pairs of one field. */
export interface ActivityLogValueFilterProps {
  /** The toolbar filter key: `party` for the counterpart, else the field. */
  name: string;
  /** The field the options come from (`GET {area}/filter/{field}`), which also names the picker. */
  field: string;
  /** May hold several names for one id (a renamed party); they are folded into one option. */
  options: ActivityLogFilterValueDto[];
  isLoading?: boolean;
}

export interface ActivityLogTabPanelProps {
  area: ActivityLogArea;
  direction: ActivityLogDirection;
  onDirectionChange: (direction: ActivityLogDirection) => void;
  /** The directions to offer, in order; both unless given. */
  directions?: ActivityLogDirection[];
  /**Names the directions */
  reporteeKind?: ActivityLogReporteeKind;
  /** Display name of the reportee the log is shown for. */
  reporteeName: string;
  /**The toolbar's filter state */
  filterState: FilterState;
  onFilterStateChange: (filterState: FilterState) => void;
  /**
   * The kinds of access to offer in the access kind filter, in order; the filter is left out when
   * none are given, as in an area whose log holds one kind only.
   */
  accessKinds?: ActivityLogAccessKind[];
  /**
   * The value filters to offer, in order: the party filter for the counterpart of the direction and
   * one per other field the area reports. The period can always be chosen.
   */
  valueFilters: ActivityLogValueFilterProps[];
  /**
   * Called with what the user types in a picker, and '' when the search is cleared or the picker
   * closes, so its options can be looked up on the server.
   */
  onValueFilterSearch?: (name: string, term: string) => void;
  /** Entries as returned by the API for the current direction and filter, newest first. */
  entries: ActivityLogDto[];
  isLoading?: boolean;
  isError?: boolean;
  hasMore?: boolean;
  isLoadingMore?: boolean;
  onLoadMore?: () => void;
}

interface ValueFilterSettings {
  /** Receives the search text as typed, and '' when the search is cleared or the picker closes. */
  onSearch?: (term: string) => void;
  isLoading?: boolean;
  /** Whether choosing a value replaces the previous choice instead of adding to it. */
  singleSelect?: boolean;
  /** Whether the picker has a search box; left out for a short, fixed list of values. */
  searchable?: boolean;
}

const toValueFilter = (
  name: string,
  title: string,
  values: ActivityLogFilterValueDto[],
  { onSearch, isLoading, singleSelect = false, searchable = true }: ValueFilterSettings,
): FilterProps => ({
  id: name,
  name,
  title,
  label: title,
  removable: true,
  loading: isLoading,
  ...(searchable && {
    searchable: true,
    search: {
      name: `${name}-search`,
      onChange: (event) => onSearch?.((event.target as HTMLInputElement).value),
      onClear: () => onSearch?.(''),
    },
    // The picker's own search box starts out empty each time it opens, so the lookup must too.
    onOpenChange: (open) => {
      if (!open) {
        onSearch?.('');
      }
    },
  }),
  items: values.map((value) => ({
    id: `${name}-${value.id}`,
    value: value.id,
    name,
    role: singleSelect ? 'radio' : 'checkbox',
    label: value.name,
    ...(searchable && { searchWords: [value.name] }),
  })),
});

const DEFAULT_DIRECTIONS: ActivityLogDirection[] = ['from', 'to'];

export const ActivityLogTabPanel = ({
  area,
  direction,
  onDirectionChange,
  directions = DEFAULT_DIRECTIONS,
  reporteeKind = 'organization',
  reporteeName,
  filterState,
  onFilterStateChange,
  accessKinds,
  valueFilters,
  onValueFilterSearch,
  entries,
  isLoading = false,
  isError = false,
  hasMore = false,
  isLoadingMore = false,
  onLoadMore,
}: ActivityLogTabPanelProps) => {
  const { t } = useTranslation();
  const locale = getActivityLogLocale(useLanguageCode());

  const directionLabel = (option: ActivityLogDirection): string =>
    reporteeKind === 'organization'
      ? t(`activity_log_page.direction_${option}`)
      : t(`activity_log_page.direction_${option}_me`);

  const dateLabelPrefix = t('activity_log_page.filter_date');
  const accessKindLabel = t('activity_log_page.filter_access_kind');
  const hasActiveFilter = Object.values(filterState).some((values) => (values ?? []).length > 0);

  // What the area calls the field: its own name, except for resources.
  const valueFilterTerm = (filter: ActivityLogValueFilterProps): string =>
    filter.field === 'resource' ? getActivityLogResourceTerm(area) : filter.field;
  // The party filter is named for the side it applies to; the others for their field.
  const valueFilterLabel = (filter: ActivityLogValueFilterProps): string => {
    if (filter.name === ACTIVITY_LOG_PARTY_FILTER) {
      return direction === 'from'
        ? t('activity_log_page.filter_party_to')
        : t('activity_log_page.filter_party_from');
    }
    return t(`activity_log_page.filter_field.${valueFilterTerm(filter)}`);
  };
  const valueFilterOptions = useMemo(
    () =>
      Object.fromEntries(
        valueFilters.map((filter) => [filter.name, getActivityLogFilterOptions(filter.options)]),
      ),
    [valueFilters],
  );
  const toolbarValueFilters = valueFilters.map((filter) =>
    toValueFilter(filter.name, valueFilterLabel(filter), valueFilterOptions[filter.name], {
      onSearch: onValueFilterSearch && ((term) => onValueFilterSearch(filter.name, term)),
      isLoading: filter.isLoading,
      // The log is read for one counterpart at a time; the other filters combine freely.
      singleSelect: filter.name === ACTIVITY_LOG_PARTY_FILTER,
    }),
  );
  // A fixed choice among the kinds of access the area holds, any number of them at a time.
  const accessKindOptions = useMemo(
    () =>
      (accessKinds ?? []).map((kind) => ({
        id: kind,
        name: t(`activity_log_page.access_kind.${kind}`),
      })),
    [accessKinds, t],
  );
  const accessKindFilter =
    accessKindOptions.length > 0
      ? toValueFilter(ACTIVITY_LOG_ACCESS_KIND_FILTER, accessKindLabel, accessKindOptions, {
          searchable: false,
        })
      : undefined;
  const dateFilter: FilterProps = {
    id: ACTIVITY_LOG_DATE_FILTER,
    name: ACTIVITY_LOG_DATE_FILTER,
    title: dateLabelPrefix,
    label: dateLabelPrefix,
    removable: true,
    as: SelectDateFilter,
    items: [
      {
        id: `${ACTIVITY_LOG_DATE_FILTER}-picker`,
        name: 'datepicker',
        role: 'datepicker',
        icon: CalendarIcon,
        title: t('activity_log_page.filter_date_pick'),
        linkIcon: true,
      },
    ],
  };

  const getFilterLabel = (name: string, values?: (string | number)[]) => {
    if (name === ACTIVITY_LOG_ACCESS_KIND_FILTER) {
      return getActivityLogFilterLabel(accessKindLabel, values, accessKindOptions, (count) =>
        t('activity_log_page.filter_count.access_kind', { count }),
      );
    }
    if (name === ACTIVITY_LOG_DATE_FILTER) {
      return getActivityLogDateFilterLabel({
        prefix: dateLabelPrefix,
        fromDate: filterState.fromDate?.[0]?.toString(),
        toDate: filterState.toDate?.[0]?.toString(),
        locale,
        t,
      });
    }
    const filter = valueFilters.find((candidate) => candidate.name === name);
    return filter
      ? getActivityLogFilterLabel(
          valueFilterLabel(filter),
          values,
          valueFilterOptions[name],
          (count) => t(`activity_log_page.filter_count.${valueFilterTerm(filter)}`, { count }),
        )
      : undefined;
  };

  const isEmpty = !isError && !isLoading && entries.length === 0;
  const statusMessage = () => {
    if (isError) {
      return null;
    }
    if (isLoading) {
      return t('activity_log_page.loading');
    }
    if (isEmpty) {
      return (
        <DsParagraph data-color='info'>
          {hasActiveFilter ? t('activity_log_page.no_results') : t('activity_log_page.empty')}
        </DsParagraph>
      );
    }
    return t('activity_log_page.showing_entries', { count: entries.length });
  };

  return (
    <div className={classes.panel}>
      lollllll
      {directions.length > 1 && (
        <FieldsetBase
          legend={t('activity_log_page.direction_legend')}
          className={classes.directionFieldset}
        >
          <RadioOptions
            name={`${area}-direction`}
            inline
            options={directions.map((option) => ({
              value: option,
              label: directionLabel(option),
              checked: direction === option,
              onChange: () => onDirectionChange(option),
            }))}
          />
        </FieldsetBase>
      )}
      <Toolbar
        filter={{
          filterState,
          onFilterStateChange,
          addLabel: t('activity_log_page.add_filter'),
          addNextLabel: t('activity_log_page.add_another_filter'),
          removeLabel: t('activity_log_page.remove_filter'),
          resetLabel: t('activity_log_page.reset_filters'),
          getFilterLabel,
          filters: [
            ...(accessKindFilter ? [accessKindFilter] : []),
            ...toolbarValueFilters,
            dateFilter,
          ],
        }}
      />
      {isError && (
        <DsAlert
          data-color='danger'
          role='alert'
        >
          {t('activity_log_page.load_error')}
        </DsAlert>
      )}
      <StatusMessageForScreenReader visible={isEmpty}>
        {statusMessage()}
      </StatusMessageForScreenReader>
      {!isError && (
        <ActivityLogTimeline
          area={area}
          direction={direction}
          reporteeName={reporteeName}
          entries={entries}
          isLoading={isLoading}
          hasMore={hasMore}
          isLoadingMore={isLoadingMore}
          onLoadMore={onLoadMore}
        />
      )}
    </div>
  );
};

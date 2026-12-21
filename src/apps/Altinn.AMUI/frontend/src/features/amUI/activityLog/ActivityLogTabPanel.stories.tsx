import React, { useState } from 'react';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { RootProvider } from '@altinn/altinn-components';

import { ActivityLogTabPanel } from './ActivityLogTabPanel';
import {
  getSampleActivityLog,
  sampleActivityLogEntries,
  sampleConnectionsActivityLogEntries,
  sampleConnectionsActivityTypes,
  sampleConnectionsFilterFields,
  sampleFilterFields,
  sampleReportee,
  sampleRequestActivityLogEntries,
  sampleRequestActivityTypes,
  sampleRequestFilterFields,
} from './activityLogSampleData';
import type { ActivityLogArea, ActivityLogDto, ActivityTypeDto } from './types';
import {
  getActivityLogAccessKinds,
  getActivityLogValueFilters,
  getSelectedAccessKinds,
  getSelectedIds,
  useActivityLogQueryState,
} from './useActivityLogQueryState';

const STORY_PAGE_SIZE = 4;

interface StoryArgs {
  area?: ActivityLogArea;
  isLoading?: boolean;
  isError?: boolean;
  empty?: boolean;
}

const sampleByArea: Record<
  ActivityLogArea,
  { filterFields: string[]; entries: ActivityLogDto[]; types?: ActivityTypeDto[] }
> = {
  maskinporten: { filterFields: sampleFilterFields, entries: sampleActivityLogEntries },
  connections: {
    filterFields: sampleConnectionsFilterFields,
    entries: sampleConnectionsActivityLogEntries,
    types: sampleConnectionsActivityTypes,
  },
  request: {
    filterFields: sampleRequestFilterFields,
    entries: sampleRequestActivityLogEntries,
    types: sampleRequestActivityTypes,
  },
};

const ActivityLogTabPanelStory = ({
  area = 'maskinporten',
  isLoading,
  isError,
  empty,
}: StoryArgs) => {
  const { direction, changeDirection, filterState, changeFilterState, after, before } =
    useActivityLogQueryState();
  const [pageNo, setPageNo] = useState(0);
  const [search, setSearch] = useState<{ name: string; term: string }>();

  // The connections and request logs mix kinds of access, so their catalogs give the kind filter
  // its options.
  const { filterFields, entries: allEntries, types } = sampleByArea[area];
  const accessKinds = types ? getActivityLogAccessKinds(types) : undefined;

  const valueFilters = getActivityLogValueFilters(filterFields, direction);
  const selectedIdsByName = Object.fromEntries(
    valueFilters.map((filter) => [filter.name, getSelectedIds(filterState, filter.name)]),
  );
  const { entries, optionsByName, hasMore } = getSampleActivityLog(
    {
      direction,
      valueFilters,
      selectedIdsByName,
      accessKinds: getSelectedAccessKinds(filterState),
      search,
      after,
      before,
      pageNo,
      pageSize: STORY_PAGE_SIZE,
    },
    empty ? [] : allEntries,
  );

  return (
    <ActivityLogTabPanel
      area={area}
      direction={direction}
      onDirectionChange={(newDirection) => {
        changeDirection(newDirection);
        setPageNo(0);
      }}
      reporteeName={sampleReportee.name}
      filterState={filterState}
      onFilterStateChange={(newFilterState) => {
        changeFilterState(newFilterState);
        setPageNo(0);
      }}
      accessKinds={accessKinds}
      valueFilters={valueFilters.map((filter) => ({
        name: filter.name,
        field: filter.field,
        options: optionsByName[filter.name] ?? [],
      }))}
      onValueFilterSearch={(name, term) => setSearch(term ? { name, term } : undefined)}
      entries={entries}
      isLoading={isLoading}
      isError={isError}
      hasMore={hasMore}
      onLoadMore={() => setPageNo((current) => current + 1)}
    />
  );
};

const meta: Meta<StoryArgs> = {
  title: 'Features/AMUI/ActivityLog/ActivityLogTabPanel',
  // Keyed by area, so a filter chosen in one area is not kept, hidden, in the other.
  render: (args) => (
    <ActivityLogTabPanelStory
      key={args.area}
      {...args}
    />
  ),
  argTypes: {
    area: { control: 'radio', options: ['maskinporten', 'connections', 'request'] },
  },
  decorators: [
    (Story) => (
      <RootProvider>
        <Story />
      </RootProvider>
    ),
  ],
};

export default meta;

type Story = StoryObj<StoryArgs>;

export const Maskinporten: Story = { args: {} };

export const Connections: Story = { args: { area: 'connections' } };

export const Request: Story = { args: { area: 'request' } };

export const Loading: Story = { args: { isLoading: true } };

export const Empty: Story = { args: { empty: true } };

export const ErrorState: Story = { args: { isError: true } };

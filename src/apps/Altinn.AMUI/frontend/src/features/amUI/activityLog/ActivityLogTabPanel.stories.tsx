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
} from './activityLogSampleData';
import type { ActivityLogArea } from './types';
import {
  getActivityLogAccessKinds,
  getActivityLogValueFilters,
  getSelectedAccessKinds,
  getSelectedIds,
  useActivityLogQueryState,
} from './useActivityLogQueryState';

const STORY_PAGE_SIZE = 4;

interface StoryArgs {
  area?: Extract<ActivityLogArea, 'maskinporten' | 'connections'>;
  isLoading?: boolean;
  isError?: boolean;
  empty?: boolean;
}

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

  // The connections log mixes kinds of access, so its catalog gives the kind filter its options.
  const isConnections = area === 'connections';
  const filterFields = isConnections ? sampleConnectionsFilterFields : sampleFilterFields;
  const allEntries = isConnections ? sampleConnectionsActivityLogEntries : sampleActivityLogEntries;
  const accessKinds = isConnections
    ? getActivityLogAccessKinds(sampleConnectionsActivityTypes)
    : undefined;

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
    area: { control: 'radio', options: ['maskinporten', 'connections'] },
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

export const Loading: Story = { args: { isLoading: true } };

export const Empty: Story = { args: { empty: true } };

export const ErrorState: Story = { args: { isError: true } };

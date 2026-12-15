import React from 'react';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, type Mock, vi } from 'vitest';

import * as activityLogApi from '@/rtk/features/activityLogApi';

import {
  ACTIVITY_LOG_FILTER_PAGE_SIZE,
  ACTIVITY_LOG_PAGE_SIZE,
  ActivityLogTab,
} from './ActivityLogTab';
import {
  sampleActivityLogEntries,
  sampleConnectionsActivityLogEntries,
  sampleConnectionsActivityTypes,
  sampleConnectionsFilterFields,
  sampleFilterFields,
  sampleRequestActivityLogEntries,
  sampleRequestActivityTypes,
  sampleRequestFilterFields,
} from './activityLogSampleData';
import type { ActivityLogArea } from './types';

vi.mock('@/rtk/features/activityLogApi', () => ({
  useGetActivityLogInfiniteQuery: vi.fn(),
  useGetActivityLogFilterValuesQuery: vi.fn(),
  useGetActivityLogFilterOptionsQuery: vi.fn(),
  useGetActivityLogFilterFieldsQuery: vi.fn(),
  useGetActivityLogTypesQuery: vi.fn(),
}));

// No i18n instance is initialised in tests; `t` returns the key, and every sentence template exists.
vi.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string) => key,
    i18n: { exists: () => true, language: 'no_nb', resolvedLanguage: 'no_nb' },
  }),
  Trans: ({ i18nKey }: { i18nKey: string }) => <>{i18nKey}</>,
}));

const fetchNextPage = vi.fn();
const reporteeUuid = 'cd35779b-b174-4ecc-bbef-ece13611be7f';

vi.mock('@/resources/Cookie/CookieMethods', () => ({
  getCookie: (name: string) => (name === 'AltinnPartyUuid' ? reporteeUuid : ''),
}));

/** The query hooks are mocked with only the fields the tab reads. */
const mockHookResult = (hook: unknown, result: object) => (hook as Mock).mockReturnValue(result);

const setActivityLog = ({
  pages = [],
  isFetching = false,
  isError = false,
  hasNextPage = false,
}: {
  pages?: (typeof sampleActivityLogEntries)[];
  isFetching?: boolean;
  isError?: boolean;
  hasNextPage?: boolean;
}) => {
  const data = { pages: pages.map((entries) => ({ data: entries, links: {} })), pageParams: [] };
  mockHookResult(activityLogApi.useGetActivityLogInfiniteQuery, {
    data,
    currentData: isFetching ? undefined : data,
    isFetching,
    isError,
    hasNextPage,
    fetchNextPage,
    isFetchingNextPage: false,
  });
};

/** What the pickers offer before the user searches, by field. */
const defaultOptions = {
  to: [
    { id: 'lise-larsen-as', name: 'Lise Larsen AS' },
    { id: 'fysio-partner-as', name: 'Fysio Partner AS' },
  ],
  from: [{ id: 'skatteetaten', name: 'Skatteetaten' }],
  by: [
    { id: 'helle-hovedadmin', name: 'Helle Hovedadmin' },
    { id: 'kari-klientadmin', name: 'Kari Klientadmin' },
  ],
  resource: [{ id: 'altinn:lonn:read', name: 'altinn:lonn:read' }],
};

const renderTab = (area: ActivityLogArea = 'maskinporten') =>
  render(
    <ActivityLogTab
      area={area}
      reporteeName='Fysioterapeutene AS'
    />,
  );

const addFilter = async (label: string) => {
  await userEvent.click(screen.getByRole('button', { name: /activity_log_page.add_/ }));
  await userEvent.click(screen.getByText(label));
  // The toolbar opens an added filter on the next animation frame, which jsdom does not run.
  const filterButton = await screen.findByRole('button', { name: label });
  if (filterButton.getAttribute('aria-expanded') !== 'true') {
    await userEvent.click(filterButton);
  }
};

describe('ActivityLogTab', () => {
  beforeEach(() => {
    fetchNextPage.mockReset();
    mockHookResult(activityLogApi.useGetActivityLogFilterOptionsQuery, {
      data: defaultOptions,
      isLoading: false,
    });
    mockHookResult(activityLogApi.useGetActivityLogFilterValuesQuery, {
      currentData: { data: [{ id: 'lise-larsen-as', name: 'Lise Larsen AS' }], links: {} },
    });
    mockHookResult(activityLogApi.useGetActivityLogFilterFieldsQuery, { data: sampleFilterFields });
    mockHookResult(activityLogApi.useGetActivityLogTypesQuery, { data: undefined });
  });

  it('queries the area for access given by the reportee, with a parameter per reported field', () => {
    setActivityLog({ pages: [sampleActivityLogEntries.slice(0, 2)] });
    renderTab();

    const search = {
      area: 'maskinporten',
      party: reporteeUuid,
      direction: 'from',
      to: [],
      by: [],
      resource: [],
      typeId: [],
      after: undefined,
      before: undefined,
    };
    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenCalledWith({
      ...search,
      pageSize: ACTIVITY_LOG_PAGE_SIZE,
    });
    expect(activityLogApi.useGetActivityLogFilterOptionsQuery).toHaveBeenCalledWith(
      {
        ...search,
        orderBy: 'When',
        pageSize: ACTIVITY_LOG_FILTER_PAGE_SIZE,
        fields: ['to', 'by', 'resource'],
      },
      { skip: false },
    );
    expect(activityLogApi.useGetActivityLogFilterValuesQuery).toHaveBeenCalledWith(
      expect.objectContaining({ term: '' }),
      { skip: true },
    );
  });

  it('offers a picker per field the area reports that the tab supports, besides the period', async () => {
    setActivityLog({ pages: [] });
    renderTab();

    await userEvent.click(screen.getByRole('button', { name: 'activity_log_page.add_filter' }));

    expect(screen.getByText('activity_log_page.filter_party_to')).toBeInTheDocument();
    expect(screen.getByText('activity_log_page.filter_field.by')).toBeInTheDocument();
    // The Maskinporten log calls its resources scopes.
    expect(screen.getByText('activity_log_page.filter_field.scope')).toBeInTheDocument();
    expect(screen.getByText('activity_log_page.filter_date')).toBeInTheDocument();
    expect(screen.queryByText('activity_log_page.filter_party_from')).not.toBeInTheDocument();
    // The area reports source and activity type too, but the tab does not offer them.
    expect(screen.queryByText('activity_log_page.filter_field.source')).not.toBeInTheDocument();
    expect(
      screen.queryByText('activity_log_page.filter_field.activitytype'),
    ).not.toBeInTheDocument();
    // The Maskinporten log holds one kind of access, so the kind is not a filter and its catalog
    // is not fetched.
    expect(screen.queryByText('activity_log_page.filter_access_kind')).not.toBeInTheDocument();
    expect(activityLogApi.useGetActivityLogTypesQuery).toHaveBeenCalledWith(
      { area: 'maskinporten' },
      { skip: true },
    );
  });

  it('offers only the filters whose field the area reports', async () => {
    mockHookResult(activityLogApi.useGetActivityLogFilterFieldsQuery, { data: ['to'] });
    setActivityLog({ pages: [] });
    renderTab();

    expect(activityLogApi.useGetActivityLogFilterOptionsQuery).toHaveBeenCalledWith(
      expect.objectContaining({ fields: ['to'] }),
      { skip: false },
    );
    const entriesArgs = (activityLogApi.useGetActivityLogInfiniteQuery as Mock).mock.lastCall;
    expect(entriesArgs?.[0]).toHaveProperty('to', []);
    expect(entriesArgs?.[0]).not.toHaveProperty('by');

    await userEvent.click(screen.getByRole('button', { name: 'activity_log_page.add_filter' }));
    expect(screen.getByText('activity_log_page.filter_party_to')).toBeInTheDocument();
    expect(screen.getByText('activity_log_page.filter_date')).toBeInTheDocument();
    expect(screen.queryByText('activity_log_page.filter_field.by')).not.toBeInTheDocument();
  });

  it('narrows the query by the field a value is chosen in', async () => {
    setActivityLog({ pages: [] });
    renderTab();

    await addFilter('activity_log_page.filter_field.scope');
    await userEvent.click(screen.getByText('altinn:lonn:read'));

    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ resource: ['altinn:lonn:read'], by: [] }),
    );
    expect(activityLogApi.useGetActivityLogFilterOptionsQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ resource: ['altinn:lonn:read'] }),
      { skip: false },
    );
  });

  it('narrows to one party at a time, the last one chosen', async () => {
    setActivityLog({ pages: [] });
    renderTab();

    await addFilter('activity_log_page.filter_party_to');
    await userEvent.click(screen.getByText('Lise Larsen AS'));

    // One choice is the whole answer, so the picker closes on it.
    expect(screen.queryByText('Fysio Partner AS')).not.toBeInTheDocument();
    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ to: ['lise-larsen-as'] }),
    );

    await userEvent.click(
      screen.getByRole('button', { name: 'activity_log_page.filter_party_to: Lise Larsen AS' }),
    );
    await userEvent.click(screen.getByText('Fysio Partner AS'));

    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ to: ['fysio-partner-as'] }),
    );
  });

  it('combines every value chosen in the other pickers', async () => {
    setActivityLog({ pages: [] });
    renderTab();

    await addFilter('activity_log_page.filter_field.by');
    await userEvent.click(screen.getByText('Helle Hovedadmin'));
    await userEvent.click(screen.getByText('Kari Klientadmin'));

    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ by: ['helle-hovedadmin', 'kari-klientadmin'] }),
    );
  });

  it('looks the values up on the server with what the user types in a picker', async () => {
    setActivityLog({ pages: [] });
    renderTab();

    await addFilter('activity_log_page.filter_party_to');
    await userEvent.type(screen.getByRole('combobox'), 'lise');

    await waitFor(() =>
      expect(activityLogApi.useGetActivityLogFilterValuesQuery).toHaveBeenLastCalledWith(
        expect.objectContaining({ field: 'to', term: 'lise' }),
        { skip: false },
      ),
    );
    // The entries and the other pickers keep the full search, without the term.
    const lastEntriesArgs = (activityLogApi.useGetActivityLogInfiniteQuery as Mock).mock.lastCall;
    expect(lastEntriesArgs?.[0]).not.toHaveProperty('term');
    const lastOptionsArgs = (activityLogApi.useGetActivityLogFilterOptionsQuery as Mock).mock
      .lastCall;
    expect(lastOptionsArgs?.[0]).not.toHaveProperty('term');
  });

  it('renders every entry fetched so far and loads the next page on request', async () => {
    setActivityLog({
      pages: [sampleActivityLogEntries.slice(0, 2), sampleActivityLogEntries.slice(2, 3)],
      hasNextPage: true,
    });
    renderTab();

    expect(screen.getAllByText(/events\.assignment\.created\.from/)).toHaveLength(2);
    expect(screen.getAllByText(/events\.assignment\.deleted\.from/)).toHaveLength(1);

    await userEvent.click(screen.getByRole('button', { name: 'activity_log_page.load_more' }));
    expect(fetchNextPage).toHaveBeenCalledTimes(1);
  });

  it('queries the givers when the direction is switched to access received', async () => {
    setActivityLog({ pages: [] });
    renderTab();

    await userEvent.click(screen.getByRole('radio', { name: 'activity_log_page.direction_to' }));

    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ direction: 'to', from: [] }),
    );
    expect(activityLogApi.useGetActivityLogFilterOptionsQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({
        direction: 'to',
        from: [],
        fields: ['from', 'by', 'resource'],
      }),
      { skip: false },
    );
  });

  it('queries the period once dates are chosen and the date picker is left', async () => {
    setActivityLog({ pages: [] });
    renderTab();

    await addFilter('activity_log_page.filter_date');
    await userEvent.click(screen.getByText('activity_log_page.filter_date_pick'));

    // Choosing the dates alone changes nothing; the picker commits them when it is left.
    fireEvent.change(document.querySelector('input[name="fromDate"]') as HTMLInputElement, {
      target: { value: '2025-01-01' },
    });
    fireEvent.change(document.querySelector('input[name="toDate"]') as HTMLInputElement, {
      target: { value: '2025-01-31' },
    });
    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ after: undefined, before: undefined }),
    );

    await userEvent.keyboard('{Escape}');

    const bounds = {
      after: new Date('2025-01-01T00:00:00').toISOString(),
      before: new Date('2025-01-31T23:59:59.999').toISOString(),
    };
    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining(bounds),
    );
    expect(activityLogApi.useGetActivityLogFilterOptionsQuery).toHaveBeenLastCalledWith(
      expect.objectContaining(bounds),
      { skip: false },
    );
  });

  it('shows the skeleton rather than the previous entries while a new query fetching', () => {
    setActivityLog({
      pages: [sampleActivityLogEntries.slice(0, 2)],
      isFetching: true,
      hasNextPage: true,
    });
    renderTab();

    expect(screen.queryByText(/events\.assignment/)).not.toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: 'activity_log_page.load_more' }),
    ).not.toBeInTheDocument();
  });

  it('shows an alert when the log cannot be loaded', () => {
    setActivityLog({ isError: true });
    renderTab();

    expect(screen.getByRole('alert')).toHaveTextContent('activity_log_page.load_error');
  });
});

describe('ActivityLogTab for the connections area', () => {
  const packageTypeIds = [
    'package-created',
    'package-deleted',
    'delegated-package-created',
    'delegated-package-deleted',
  ];

  beforeEach(() => {
    fetchNextPage.mockReset();
    mockHookResult(activityLogApi.useGetActivityLogFilterOptionsQuery, {
      data: defaultOptions,
      isLoading: false,
    });
    mockHookResult(activityLogApi.useGetActivityLogFilterValuesQuery, { currentData: undefined });
    mockHookResult(activityLogApi.useGetActivityLogFilterFieldsQuery, {
      data: sampleConnectionsFilterFields,
    });
    mockHookResult(activityLogApi.useGetActivityLogTypesQuery, {
      data: sampleConnectionsActivityTypes,
    });
  });

  it('fetches the catalog and offers the kind of access first, naming resources single services', async () => {
    setActivityLog({ pages: [] });
    renderTab('connections');

    expect(activityLogApi.useGetActivityLogTypesQuery).toHaveBeenCalledWith(
      { area: 'connections' },
      { skip: false },
    );

    await userEvent.click(screen.getByRole('button', { name: 'activity_log_page.add_filter' }));

    const menuItems = screen.getAllByRole('menuitem').map((item) => item.textContent);
    expect(menuItems[0]).toBe('activity_log_page.filter_access_kind');
    expect(menuItems).toContain('activity_log_page.filter_party_to');
    expect(menuItems).toContain('activity_log_page.filter_field.via');
    expect(menuItems).toContain('activity_log_page.filter_field.role');
    expect(menuItems).toContain('activity_log_page.filter_field.package');
    expect(menuItems).toContain('activity_log_page.filter_field.resource');
    expect(menuItems).not.toContain('activity_log_page.filter_field.scope');
    expect(menuItems[menuItems.length - 1]).toBe('activity_log_page.filter_date');
  });

  it('does not offer the kind of access until the catalog has answered', async () => {
    mockHookResult(activityLogApi.useGetActivityLogTypesQuery, { data: undefined });
    setActivityLog({ pages: [] });
    renderTab('connections');

    await userEvent.click(screen.getByRole('button', { name: 'activity_log_page.add_filter' }));

    expect(screen.queryByText('activity_log_page.filter_access_kind')).not.toBeInTheDocument();
    expect(screen.getByText('activity_log_page.filter_date')).toBeInTheDocument();
  });

  it('sends the catalog entries of every chosen kind as typeId, to the entries and the pickers', async () => {
    setActivityLog({ pages: [] });
    renderTab('connections');

    await addFilter('activity_log_page.filter_access_kind');
    expect(screen.getByText('activity_log_page.access_kind.package')).toBeInTheDocument();
    expect(screen.getByText('activity_log_page.access_kind.resource')).toBeInTheDocument();
    expect(screen.getByText('activity_log_page.access_kind.instance')).toBeInTheDocument();
    expect(screen.getByText('activity_log_page.access_kind.role')).toBeInTheDocument();

    await userEvent.click(screen.getByText('activity_log_page.access_kind.package'));

    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ typeId: packageTypeIds }),
    );
    expect(activityLogApi.useGetActivityLogFilterOptionsQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ typeId: packageTypeIds }),
      { skip: false },
    );

    // The kinds combine, and the chip names the chosen kinds.
    await userEvent.click(screen.getByText('activity_log_page.access_kind.role'));

    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({
        typeId: ['assignment-created', 'assignment-deleted', ...packageTypeIds],
      }),
    );
    expect(
      screen.getByRole('button', {
        name: 'activity_log_page.filter_access_kind: activity_log_page.access_kind.package, activity_log_page.access_kind.role',
      }),
    ).toBeInTheDocument();
  });

  it('keeps the chosen kinds when the direction changes', async () => {
    setActivityLog({ pages: [] });
    renderTab('connections');

    await addFilter('activity_log_page.filter_access_kind');
    await userEvent.click(screen.getByText('activity_log_page.access_kind.instance'));
    await userEvent.click(screen.getByRole('radio', { name: 'activity_log_page.direction_to' }));

    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({
        direction: 'to',
        typeId: ['instance-created', 'instance-updated', 'instance-deleted'],
      }),
    );
  });

  it('describes delegations with their own sentence', () => {
    const delegations = sampleConnectionsActivityLogEntries.filter(
      (entry) => entry.type === 'Delegation',
    );
    setActivityLog({ pages: [delegations] });
    renderTab('connections');

    expect(screen.getAllByText(/events\.delegation\.created\.from/)).toHaveLength(1);
    expect(screen.getAllByText(/events\.delegation\.deleted\.from/)).toHaveLength(1);
  });
});

describe('ActivityLogTab for the request area', () => {
  beforeEach(() => {
    fetchNextPage.mockReset();
    mockHookResult(activityLogApi.useGetActivityLogFilterOptionsQuery, {
      data: {},
      isLoading: false,
    });
    mockHookResult(activityLogApi.useGetActivityLogFilterValuesQuery, { currentData: undefined });
    mockHookResult(activityLogApi.useGetActivityLogFilterFieldsQuery, {
      data: sampleRequestFilterFields,
    });
    mockHookResult(activityLogApi.useGetActivityLogTypesQuery, {
      data: sampleRequestActivityTypes,
    });
  });

  it('fetches the request area and offers the filters it reports', async () => {
    setActivityLog({ pages: [] });
    renderTab('request');

    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({ area: 'request', direction: 'from' }),
    );

    await userEvent.click(screen.getByRole('button', { name: 'activity_log_page.add_filter' }));

    expect(screen.getAllByRole('menuitem').map((item) => item.textContent)).toEqual([
      'activity_log_page.filter_access_kind',
      'activity_log_page.filter_party_to',
      'activity_log_page.filter_field.by',
      'activity_log_page.filter_field.package',
      'activity_log_page.filter_field.resource',
      'activity_log_page.filter_date',
    ]);
  });

  it('offers packages and single services as the kind of access, sent as typeId', async () => {
    setActivityLog({ pages: [] });
    renderTab('request');

    await addFilter('activity_log_page.filter_access_kind');
    expect(screen.queryByText('activity_log_page.access_kind.role')).not.toBeInTheDocument();
    expect(screen.queryByText('activity_log_page.access_kind.instance')).not.toBeInTheDocument();

    await userEvent.click(screen.getByText('activity_log_page.access_kind.resource'));

    expect(activityLogApi.useGetActivityLogInfiniteQuery).toHaveBeenLastCalledWith(
      expect.objectContaining({
        typeId: ['request-resource-sent', 'request-resource-rights-changed'],
      }),
    );
  });

  it('describes each entry by what happened to the request', () => {
    setActivityLog({
      pages: [
        sampleRequestActivityLogEntries.filter((entry) => entry.fromId === 'fysioterapeutene-as'),
      ],
    });
    renderTab('request');

    expect(screen.getAllByText(/events\.request\.created\.pending\.from/)).toHaveLength(2);
    expect(screen.getAllByText(/events\.request\.created\.draft\.from/)).toHaveLength(1);
    expect(screen.getAllByText(/events\.request\.updated\.approved\.from/)).toHaveLength(1);
    expect(screen.getAllByText(/events\.request\.updated\.rejected\.from/)).toHaveLength(1);
    expect(screen.getAllByText(/events\.request\.updated\.withdrawn\.from/)).toHaveLength(1);
    // Every key exists in the tests, so the changed rights get a key for their status too.
    expect(screen.getAllByText(/events\.request\.rightschanged\./)).toHaveLength(1);
  });
});

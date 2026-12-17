import { beforeEach, describe, expect, it, vi } from 'vitest';
import { renderHook, waitFor } from '@testing-library/react';

import * as requestApiModule from '@/rtk/features/requestApi';
import type { EnrichedResourceRequest, RequestStatus } from '@/rtk/features/requestApi';

import type { Request } from '../types';

import { useHandledRequests } from './useHandledRequests';

vi.mock('../../common/PartyRepresentationContext/PartyRepresentationContext', () => ({
  usePartyRepresentation: () => ({ actingParty: { id: 'acting-party' } }),
}));
vi.mock('@/rtk/features/requestApi', () => ({
  useGetEnrichedReceivedResourceRequestsQuery: vi.fn(),
  useGetEnrichedReceivedResourceRequestsV2Query: vi.fn(),
  useGetEnrichedReceivedPackageRequestsQuery: vi.fn(),
  useGetEnrichedSentResourceRequestsQuery: vi.fn(),
  useGetEnrichedSentPackageRequestsQuery: vi.fn(),
}));

const receivedV1 = vi.mocked(requestApiModule.useGetEnrichedReceivedResourceRequestsQuery);
const receivedV2 = vi.mocked(requestApiModule.useGetEnrichedReceivedResourceRequestsV2Query);
const sent = vi.mocked(requestApiModule.useGetEnrichedSentResourceRequestsQuery);

const request: Request = {
  id: 'request-group',
  type: 'accessrequest',
  createdDate: '2026-01-01',
  displayPartyName: 'Test Person',
  displayPartyType: 'person',
  partyUuid: 'other-party',
};

const resourceRequest = (
  id: string,
  status: string,
  rightKeys: Pick<EnrichedResourceRequest, 'requestedRightKeys' | 'approvedRightKeys'> = {},
): EnrichedResourceRequest =>
  ({
    id,
    status: status as RequestStatus,
    lastUpdated: `2026-01-0${id.slice(-1)}T12:00:00Z`,
    resource: { identifier: `resource-${id}` },
    ...rightKeys,
  }) as EnrichedResourceRequest;

const loaded = (data: unknown[]) =>
  ({ data, isLoading: false, isFetching: false, isError: false }) as never;

const isSkipped = (query: { mock: { lastCall?: unknown[] } }) =>
  (query.mock.lastCall?.[1] as { skip: boolean }).skip;

const statusesById = (items: { requestId: string; outcome: { status: string } }[]) =>
  Object.fromEntries(items.map((item) => [item.requestId, item.outcome.status]));

beforeEach(() => {
  vi.clearAllMocks();
  window.featureFlags = { ...window.featureFlags, enableRequestRightKeys: true };
  receivedV1.mockReturnValue(loaded([]));
  receivedV2.mockReturnValue(loaded([]));
  sent.mockReturnValue(loaded([]));
  vi.mocked(requestApiModule.useGetEnrichedReceivedPackageRequestsQuery).mockReturnValue(
    loaded([]),
  );
  vi.mocked(requestApiModule.useGetEnrichedSentPackageRequestsQuery).mockReturnValue(loaded([]));
});

describe('useHandledRequests', () => {
  it('reads received resource requests from version 2 with the feature flag', async () => {
    receivedV2.mockReturnValue(
      loaded([
        resourceRequest('r1', 'Approved'),
        resourceRequest('r2', 'ApprovedWithAdjustments'),
        resourceRequest('r3', 'Rejected'),
      ]),
    );

    const { result } = renderHook(() => useHandledRequests(request, 'received'));

    await waitFor(() => expect(result.current.handledResources).toHaveLength(3));
    expect(statusesById(result.current.handledResources)).toEqual({
      r1: 'approved',
      r2: 'approvedWithAdjustments',
      r3: 'rejected',
    });
    expect(receivedV2).toHaveBeenLastCalledWith(
      {
        party: 'acting-party',
        from: 'other-party',
        status: ['Approved', 'ApprovedWithAdjustments', 'Rejected'],
      },
      { skip: false },
    );
    expect(isSkipped(receivedV1)).toBe(true);
  });

  it('reads received resource requests from version 1 without the feature flag', async () => {
    window.featureFlags.enableRequestRightKeys = false;
    receivedV1.mockReturnValue(loaded([resourceRequest('r1', 'Approved')]));

    const { result } = renderHook(() => useHandledRequests(request, 'received'));

    await waitFor(() => expect(result.current.handledResources).toHaveLength(1));
    expect(result.current.handledResources[0].outcome.status).toBe('approved');
    expect(receivedV1).toHaveBeenLastCalledWith(
      { party: 'acting-party', from: 'other-party', status: ['Approved', 'Rejected'] },
      { skip: false },
    );
    expect(isSkipped(receivedV2)).toBe(true);
  });

  it('leaves out a request with a status that is not known', async () => {
    receivedV2.mockReturnValue(
      loaded([resourceRequest('r1', 'StatusAddedLater'), resourceRequest('r2', 'Approved')]),
    );

    const { result } = renderHook(() => useHandledRequests(request, 'received'));

    await waitFor(() => expect(result.current.handledResources).toHaveLength(1));
    expect(result.current.handledResources[0].requestId).toBe('r2');
  });

  it('tells which rights were given, and which were asked for in a rejected request', async () => {
    receivedV2.mockReturnValue(
      loaded([
        resourceRequest('r1', 'ApprovedWithAdjustments', {
          requestedRightKeys: ['read', 'write'],
          approvedRightKeys: ['read'],
        }),
        resourceRequest('r2', 'Rejected', { requestedRightKeys: ['write'] }),
        resourceRequest('r3', 'Approved'),
      ]),
    );

    const { result } = renderHook(() => useHandledRequests(request, 'received'));

    await waitFor(() => expect(result.current.handledResources).toHaveLength(3));
    const rightsById = Object.fromEntries(
      result.current.handledResources.map((item) => [item.requestId, item.handledRights]),
    );
    expect(rightsById).toEqual({
      r1: { outcome: 'given', rightKeys: ['read'] },
      r2: { outcome: 'requested', rightKeys: ['write'] },
      // An approval that does not say what was given is shown as before
      r3: undefined,
    });
  });

  it('does not tell which rights were given without the feature flag', async () => {
    window.featureFlags.enableRequestRightKeys = false;
    receivedV1.mockReturnValue(loaded([resourceRequest('r1', 'Rejected')]));

    const { result } = renderHook(() => useHandledRequests(request, 'received'));

    await waitFor(() => expect(result.current.handledResources).toHaveLength(1));
    expect(result.current.handledResources[0].handledRights).toBeUndefined();
  });

  it('reads sent resource requests from version 1 also with the feature flag', async () => {
    sent.mockReturnValue(loaded([resourceRequest('r1', 'Approved')]));

    const { result } = renderHook(() => useHandledRequests(request, 'sent'));

    await waitFor(() => expect(result.current.handledResources).toHaveLength(1));
    expect(isSkipped(sent)).toBe(false);
    expect(isSkipped(receivedV1)).toBe(true);
    expect(isSkipped(receivedV2)).toBe(true);
  });
});

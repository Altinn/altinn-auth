import { configureStore } from '@reduxjs/toolkit';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { requestApi } from './requestApi';
import { singleRightsApi } from './singleRights/singleRightsApi';

const createStore = () =>
  configureStore({
    reducer: {
      [requestApi.reducerPath]: requestApi.reducer,
      [singleRightsApi.reducerPath]: singleRightsApi.reducer,
    },
    middleware: (getDefaultMiddleware) =>
      getDefaultMiddleware().concat(requestApi.middleware, singleRightsApi.middleware),
  });

let approvalStatus: number;
const fetchMock = vi.fn((input: RequestInfo | URL) => {
  const url = input instanceof Request ? input.url : String(input);
  const isApproval = url.includes('received/approve');
  return Promise.resolve(
    new Response(JSON.stringify(isApproval ? {} : []), {
      status: isApproval ? approvalStatus : 200,
      headers: { 'content-type': 'application/json' },
    }),
  );
});

const timesRead = (path: string) =>
  fetchMock.mock.calls.filter(([input]) => {
    const url = input instanceof Request ? input.url : String(input);
    return url.includes(path);
  }).length;

/** Reads what the requester has, as the approve view does, and keeps it in use */
const readGivenRights = async (store: ReturnType<typeof createStore>) => {
  const parties = { actingParty: 'approver', from: 'approver', to: 'requester' };
  await store.dispatch(singleRightsApi.endpoints.getSingleRightsForRightholder.initiate(parties));
  await store.dispatch(
    singleRightsApi.endpoints.getResourceRights.initiate({ ...parties, resourceId: 'service' }),
  );
};

beforeEach(() => {
  approvalStatus = 200;
  fetchMock.mockClear();
  vi.stubGlobal('fetch', fetchMock);
});

afterEach(() => vi.unstubAllGlobals());

describe('requestApi', () => {
  it.each([
    ['version 2', requestApi.endpoints.approveRequestV2],
    ['version 1', requestApi.endpoints.approveRequest],
  ])('reads what the receiver has again after an approval through %s', async (_, approve) => {
    const store = createStore();
    await readGivenRights(store);

    await store.dispatch(approve.initiate({ party: 'approver', id: 'request' }));

    await vi.waitFor(() => {
      expect(timesRead('delegation/resources?')).toBe(2);
      expect(timesRead('delegation/resources/rights?')).toBe(2);
    });
  });

  it('does not read what the receiver has again when the approval fails', async () => {
    approvalStatus = 400;
    const store = createStore();
    await readGivenRights(store);

    await store.dispatch(
      requestApi.endpoints.approveRequestV2.initiate({ party: 'approver', id: 'request' }),
    );
    // Lets a refresh start, if one were to come
    await new Promise((resolve) => setTimeout(resolve, 50));

    expect(timesRead('delegation/resources?')).toBe(1);
    expect(timesRead('delegation/resources/rights?')).toBe(1);
  });
});

import { createApi } from '@reduxjs/toolkit/query/react';

import { createBaseQuery } from '@/rtk/app/baseQuery';
import type { PartyEntity } from '@/dataObjects/dtos/Party';

import { type ServiceResource, singleRightsApi } from './singleRights/singleRightsApi';
import type { AccessPackage } from './accessPackageApi';

export type RequestStatus =
  'None' | 'Draft' | 'Pending' | 'Approved' | 'Rejected' | 'Withdrawn' | 'ApprovedWithAdjustments';

export interface RequestDto {
  id: string;
  type: string;
  status: RequestStatus;
  from: PartyEntity;
  to: PartyEntity;
  lastUpdated: string;
  lastUpdatedByName?: string;
  resourceId?: string;
  /** Empty, null or left out when the whole resource is requested */
  requestedRightKeys?: string[] | null;
  /** The rights that were given when the request was approved. Only set by version 2 of the request API */
  approvedRightKeys?: string[] | null;
  packageId?: string;
}

export interface EnrichedResourceRequest extends RequestDto {
  resource: ServiceResource;
}

export interface EnrichedPackageRequest extends RequestDto {
  package: AccessPackage;
}

export interface SubunitRequestCount {
  party: PartyEntity;
  count: number;
}

export type EnrichedRequest = EnrichedResourceRequest | EnrichedPackageRequest;

export const isEnrichedPackageRequest = (
  request: EnrichedRequest,
): request is EnrichedPackageRequest => request.type === 'package';

const baseUrl = `${import.meta.env.BASE_URL}accessmanagement/api/v1/request`;

/** What a party has on services. An approved request gives rights, so it is read again */
const invalidateGivenRights = () => singleRightsApi.util.invalidateTags(['resources', 'rights']);

export const requestApi = createApi({
  reducerPath: 'requestApi',
  baseQuery: createBaseQuery(baseUrl),
  tagTypes: [
    'sentRequests',
    'receivedRequests',
    'request',
    'enrichedSentResourceRequests',
    'enrichedReceivedResourceRequests',
    'enrichedSentPackageRequests',
    'enrichedReceivedPackageRequests',
  ],
  endpoints: (builder) => ({
    // requests page queries
    getSentRequests: builder.query<
      RequestDto[],
      { party: string; to?: string; status?: RequestStatus[]; type?: 'resource' | 'package' }
    >({
      query: ({ party, to, status = [], type }) => {
        let params = `?party=${party}`;
        if (to) params += `&to=${to}`;
        for (const s of status) params += `&status=${s}`;
        if (type) params += `&type=${type}`;
        return `sent${params}`;
      },
      providesTags: ['sentRequests'],
    }),
    getReceivedRequests: builder.query<
      RequestDto[],
      { party: string; from?: string; status?: RequestStatus[]; type?: 'resource' | 'package' }
    >({
      query: ({ party, from, status = [], type }) => {
        let params = `?party=${party}`;
        if (from) params += `&from=${from}`;
        for (const s of status) params += `&status=${s}`;
        if (type) params += `&type=${type}`;
        return `received${params}`;
      },
      providesTags: ['receivedRequests'],
    }),

    // delegation modal queries and mutations
    getEnrichedSentResourceRequests: builder.query<
      EnrichedResourceRequest[],
      { party: string; to?: string; status?: RequestStatus[] }
    >({
      query: ({ party, to, status = [] }) => {
        let params = `?party=${party}`;
        if (to) params += `&to=${to}`;
        for (const s of status) params += `&status=${s}`;
        return `sent/resource${params}`;
      },
      providesTags: ['enrichedSentResourceRequests'],
    }),
    getEnrichedReceivedResourceRequests: builder.query<
      EnrichedResourceRequest[],
      { party: string; from?: string; status?: RequestStatus[] }
    >({
      query: ({ party, from, status = [] }) => {
        let params = `?party=${party}`;
        if (from) params += `&from=${from}`;
        for (const s of status) params += `&status=${s}`;
        return `received/resource${params}`;
      },
      providesTags: ['enrichedReceivedResourceRequests'],
    }),
    // Reads from version 2 of the request API, where a request approved with adjustments has its own status
    getEnrichedReceivedResourceRequestsV2: builder.query<
      EnrichedResourceRequest[],
      { party: string; from?: string; status?: RequestStatus[] }
    >({
      query: ({ party, from, status = [] }) => {
        let params = `?party=${party}`;
        if (from) params += `&from=${from}`;
        for (const s of status) params += `&status=${s}`;
        return `v2/received/resource${params}`;
      },
      providesTags: ['enrichedReceivedResourceRequests'],
    }),
    getEnrichedSentPackageRequests: builder.query<
      EnrichedPackageRequest[],
      { party: string; to?: string; status?: RequestStatus[] }
    >({
      query: ({ party, to, status = [] }) => {
        let params = `?party=${party}`;
        if (to) params += `&to=${to}`;
        for (const s of status) params += `&status=${s}`;
        return `sent/package${params}`;
      },
      providesTags: ['enrichedSentPackageRequests'],
    }),
    getEnrichedReceivedPackageRequests: builder.query<
      EnrichedPackageRequest[],
      { party: string; from?: string; status?: RequestStatus[] }
    >({
      query: ({ party, from, status = [] }) => {
        let params = `?party=${party}`;
        if (from) params += `&from=${from}`;
        for (const s of status) params += `&status=${s}`;
        return `received/package${params}`;
      },
      providesTags: ['enrichedReceivedPackageRequests'],
    }),
    createResourceRequest: builder.mutation<
      RequestDto,
      { party: string; to: string; resource: string }
    >({
      query: ({ party, to, resource }) => ({
        url: `resource?party=${party}&to=${to}&resource=${encodeURIComponent(resource)}`,
        method: 'POST',
      }),
      invalidatesTags: ['sentRequests', 'enrichedSentResourceRequests'],
    }),
    getSentResourceRequestsV2: builder.query<
      RequestDto[],
      { party: string; to?: string; status?: RequestStatus[] }
    >({
      query: ({ party, to, status = [] }) => {
        let params = `?party=${party}`;
        if (to) params += `&to=${to}`;
        for (const s of status) params += `&status=${s}`;
        return `v2/sent${params}`;
      },
      providesTags: ['sentRequests'],
    }),
    createResourceRequestV2: builder.mutation<
      RequestDto,
      { party: string; to: string; resource: string; rightKeys?: string[] }
    >({
      query: ({ party, to, resource, rightKeys }) => ({
        url: `v2/resource?party=${party}&to=${to}&resource=${encodeURIComponent(resource)}`,
        method: 'POST',
        body: rightKeys,
      }),
      invalidatesTags: ['sentRequests', 'enrichedSentResourceRequests'],
    }),
    updateResourceRequest: builder.mutation<
      RequestDto,
      { party: string; id: string; rightKeys: string[] }
    >({
      query: ({ party, id, rightKeys }) => ({
        url: `v2/sent/resource?party=${party}&id=${id}`,
        method: 'PUT',
        body: rightKeys,
      }),
      invalidatesTags: ['sentRequests', 'enrichedSentResourceRequests'],
    }),
    createPackageRequest: builder.mutation<
      RequestDto,
      { party: string; to: string; package: string }
    >({
      query: ({ party, to, package: packageId }) => ({
        url: `package?party=${party}&to=${to}&package=${encodeURIComponent(packageId)}`,
        method: 'POST',
      }),
      invalidatesTags: ['sentRequests', 'enrichedSentPackageRequests'],
    }),
    withdrawRequest: builder.mutation<RequestDto, { party: string; id: string }>({
      query: ({ party, id }) => ({
        url: `sent/withdraw?party=${party}&id=${id}`,
        method: 'DELETE',
      }),
      invalidatesTags: [
        'sentRequests',
        'enrichedSentResourceRequests',
        'enrichedSentPackageRequests',
      ],
    }),
    rejectRequest: builder.mutation<RequestDto, { party: string; id: string }>({
      query: ({ party, id }) => ({
        url: `received/reject?party=${party}&id=${id}`,
        method: 'PUT',
      }),
      invalidatesTags: [
        'receivedRequests',
        'enrichedReceivedResourceRequests',
        'enrichedReceivedPackageRequests',
      ],
    }),
    approveRequest: builder.mutation<RequestDto, { party: string; id: string }>({
      query: ({ party, id }) => ({
        url: `received/approve?party=${party}&id=${id}`,
        method: 'PUT',
      }),
      invalidatesTags: [
        'receivedRequests',
        'enrichedReceivedResourceRequests',
        'enrichedReceivedPackageRequests',
      ],
      async onQueryStarted(_, { dispatch, queryFulfilled }) {
        try {
          await queryFulfilled;
        } catch {
          return; // The one who sent the approval handles the error
        }
        dispatch(invalidateGivenRights());
      },
    }),
    // Version 2 lets the approver choose the rights to give. Without right keys, what was asked for is given
    approveRequestV2: builder.mutation<
      RequestDto,
      { party: string; id: string; rightKeys?: string[] }
    >({
      query: ({ party, id, rightKeys }) => ({
        url: `v2/received/approve?party=${party}&id=${id}`,
        method: 'PUT',
        body: rightKeys,
      }),
      invalidatesTags: ['receivedRequests', 'enrichedReceivedResourceRequests'],
      async onQueryStarted(_, { dispatch, queryFulfilled }) {
        try {
          await queryFulfilled;
        } catch {
          return; // The one who sent the approval handles the error
        }
        dispatch(invalidateGivenRights());
      },
    }),

    // count queries
    getSentRequestsCount: builder.query<number, { party: string; status?: RequestStatus[] }>({
      query: ({ party, status = [] }) => {
        let params = `?party=${party}`;
        for (const s of status) params += `&status=${s}`;
        return `sent/count${params}`;
      },
      providesTags: ['sentRequests'],
    }),
    getReceivedRequestsCount: builder.query<number, { party: string; status?: RequestStatus[] }>({
      query: ({ party, status = [] }) => {
        let params = `?party=${party}`;
        for (const s of status) params += `&status=${s}`;
        return `received/count${params}`;
      },
      providesTags: ['receivedRequests'],
    }),
    getReceivedRequestsCountForSubunits: builder.query<
      SubunitRequestCount[],
      { party: string; status?: RequestStatus[] }
    >({
      query: ({ party, status = [] }) => {
        let params = `?party=${party}`;
        for (const s of status) params += `&status=${s}`;
        return `received/count/subunits${params}`;
      },
      providesTags: ['receivedRequests'],
    }),

    // draft request page query
    getEnrichedDraftRequest: builder.query<EnrichedRequest, { id: string }>({
      query: ({ id }) => {
        return `draft/${id}`;
      },
      keepUnusedDataFor: 0,
    }),
    confirmRequest: builder.mutation<RequestDto, { party: string; id: string }>({
      query: ({ party, id }) => ({
        url: `draft/confirm?party=${party}&id=${id}`,
        method: 'PUT',
      }),
      invalidatesTags: [
        'sentRequests',
        'enrichedSentResourceRequests',
        'enrichedSentPackageRequests',
      ],
    }),
  }),
});

export const {
  useGetSentRequestsQuery,
  useGetReceivedRequestsQuery,
  useCreateResourceRequestMutation,
  useGetSentResourceRequestsV2Query,
  useCreateResourceRequestV2Mutation,
  useUpdateResourceRequestMutation,
  useCreatePackageRequestMutation,
  useWithdrawRequestMutation,
  useConfirmRequestMutation,
  useRejectRequestMutation,
  useApproveRequestMutation,
  useApproveRequestV2Mutation,
  useGetEnrichedSentResourceRequestsQuery,
  useGetEnrichedReceivedResourceRequestsQuery,
  useGetEnrichedReceivedResourceRequestsV2Query,
  useGetEnrichedSentPackageRequestsQuery,
  useGetEnrichedReceivedPackageRequestsQuery,
  useGetEnrichedDraftRequestQuery,
  useGetSentRequestsCountQuery,
  useGetReceivedRequestsCountQuery,
  useGetReceivedRequestsCountForSubunitsQuery,
} = requestApi;

export const { endpoints, reducerPath, reducer, middleware } = requestApi;

import { createApi } from '@reduxjs/toolkit/query/react';

import { createBaseQuery } from '@/rtk/app/baseQuery';
import { getCookie } from '@/resources/Cookie/CookieMethods';
import { type PartyEntity } from '@/dataObjects/dtos/Party';

export interface RoleInfo {
  id: string;
  code?: string;
  viaParty?: PartyEntity | null;
}

export interface Connection {
  party: PartyEntity;
  roles: RoleInfo[];
  viaRoles?: RoleInfo[];
  connections: Connection[];
}

export interface SimplifiedConnection {
  party: PartyEntity;
  connections: SimplifiedConnection[];
}

export type PersonInput = {
  personIdentifier: string;
  lastName: string;
};

/** A right holder is added either as a person to look up, or as a party that already exists (typically an organization). */
export type AddRightHolderArgs =
  | { personInput: PersonInput; partyUuidToBeAdded?: never }
  | { partyUuidToBeAdded: string; personInput?: never };

const baseUrl = `${import.meta.env.BASE_URL}accessmanagement/api/v1/connection`;

export const connectionApi = createApi({
  reducerPath: 'connectionApi',
  baseQuery: createBaseQuery(baseUrl),
  tagTypes: ['Connections'],
  endpoints: (builder) => ({
    addRightHolder: builder.mutation<string, AddRightHolderArgs>({
      query: (args) =>
        'personInput' in args
          ? {
              url: `reportee/${getCookie('AltinnPartyUuid')}/rightholder/person`,
              method: 'POST',
              body: JSON.stringify(args.personInput),
            }
          : {
              url: `reportee/${getCookie('AltinnPartyUuid')}/rightholder?rightholderPartyUuid=${args.partyUuidToBeAdded}`,
              method: 'POST',
            },
      transformErrorResponse: (response: {
        status: string | number;
      }): { status: string | number; data: string } => {
        return { status: response.status, data: new Date().toISOString() };
      },
      invalidatesTags: ['Connections'],
    }),
    getRightHolders: builder.query<
      Connection[],
      {
        partyUuid: string;
        fromUuid?: string;
        toUuid?: string;
        includeClientDelegations?: boolean;
        includeAgentConnections?: boolean;
      }
    >({
      query: ({
        partyUuid,
        fromUuid,
        toUuid,
        includeClientDelegations = true,
        includeAgentConnections = true,
      }) =>
        `rightholders?party=${partyUuid}&from=${fromUuid}&to=${toUuid}&includeClientDelegations=${includeClientDelegations}&includeAgentConnections=${includeAgentConnections}`,
      keepUnusedDataFor: 3,
      providesTags: ['Connections'],
      transformErrorResponse: (response: {
        status: string | number;
      }): { status: string | number; data: string } => {
        return { status: response.status, data: new Date().toISOString() };
      },
    }),
    removeRightHolder: builder.mutation<void, { party: string; to: string; from: string }>({
      query: ({ party, to, from }) => ({
        url: `reportee?party=${party}&to=${to}&from=${from}`,
        method: 'DELETE',
      }),
      transformErrorResponse: (response: {
        status: string | number;
      }): { status: string | number; data: string } => {
        return { status: response.status, data: new Date().toISOString() };
      },
    }),
    /** Deletes the system user itself, with all its rights and client delegations. Used from the users page. */
    deleteSystemUser: builder.mutation<void, { party: string; systemUser: string }>({
      query: ({ party, systemUser }) => ({
        url: `systemuser?party=${party}&systemUser=${systemUser}`,
        method: 'DELETE',
      }),
      invalidatesTags: ['Connections'],
      transformErrorResponse: (response: {
        status: string | number;
      }): { status: string | number; data: string } => {
        return { status: response.status, data: new Date().toISOString() };
      },
    }),
    getSimplifiedConnections: builder.query<SimplifiedConnection[], { partyUuid: string }>({
      query: ({ partyUuid }) => `simplified?party=${partyUuid}`,
      providesTags: ['Connections'],
    }),
  }),
});

export const {
  useGetRightHoldersQuery,
  useAddRightHolderMutation,
  useRemoveRightHolderMutation,
  useDeleteSystemUserMutation: useDeleteSystemUserFromUsersMutation,
  useGetSimplifiedConnectionsQuery,
} = connectionApi;

export const { endpoints, reducerPath, reducer, middleware } = connectionApi;

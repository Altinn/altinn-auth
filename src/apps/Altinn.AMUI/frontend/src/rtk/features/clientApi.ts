import { createApi } from '@reduxjs/toolkit/query/react';

import { type PartyEntity } from '@/dataObjects/dtos/Party';
import { getCookie } from '@/resources/Cookie/CookieMethods';
import { createBaseQuery } from '@/rtk/app/baseQuery';
import { type CompactPackage } from '@/dataObjects/dtos/accessPackage';

import { type Role } from './roleApi';
import { type PersonInput } from './connectionApi';
import { type ServiceResource } from './singleRights/singleRightsApi';

export interface ClientResource {
  id: string;
  refId: string;
  details?: ServiceResource | null;
}

export interface ClientAccess {
  role: Role;
  packages: CompactPackage[];
  resources?: ClientResource[];
}

export interface Client {
  client: PartyEntity;
  access: ClientAccess[];
}

export interface Agent {
  agent: PartyEntity;
  agentAddedAt: string;
  access: ClientAccess[];
}

export interface MyClientsByProvider {
  provider: PartyEntity;
  clients: Client[];
}

export interface AssignmentDto {
  id: string;
  roleId: string;
  fromId: string;
  toId: string;
}

/** An agent is added either as a person to look up, or as a party that already exists (typically an organization). */
export type AddAgentArgs =
  { personInput: PersonInput; to?: never } | { to: string; personInput?: never };

export interface GetClientsArgs {
  roles?: string[];
  party?: string;
}

export interface DelegationBatchPermission {
  role: string;
  packages: string[];
}

export interface DelegationBatchInput {
  values: DelegationBatchPermission[];
}

export interface DelegationDto {
  roleId: string;
  packageId: string;
  viaId: string;
  fromId: string;
  toId: string;
}

export interface ResourceDelegationBatchPermission {
  role: string;
  resources: string[];
}

export interface ResourceDelegationBatchInput {
  values: ResourceDelegationBatchPermission[];
}

export interface ResourceDelegationDto {
  roleId: string;
  resourceId: string;
  viaId: string;
  fromId: string;
  toId: string;
}

const baseUrl = `${import.meta.env.BASE_URL}accessmanagement/api/v1/clientdelegations`;

export const clientApi = createApi({
  reducerPath: 'clientApi',
  baseQuery: createBaseQuery(baseUrl),
  tagTypes: [
    'clients',
    'agents',
    'agentAccessPackages',
    'clientAccessPackages',
    'agentResources',
    'clientResources',
    'myClients',
  ],
  endpoints: (builder) => ({
    getMyClients: builder.query<MyClientsByProvider[], { provider?: string[] } | void>({
      query: (args) => {
        const providers = args?.provider?.filter((providerId) => providerId?.trim()) ?? [];
        const providerQuery = providers.length
          ? `provider=${providers.map((id) => encodeURIComponent(id)).join('&provider=')}`
          : '';
        return providerQuery ? `my/clients?${providerQuery}` : 'my/clients';
      },
      keepUnusedDataFor: 5 * 60,
      providesTags: ['myClients'],
    }),
    getClients: builder.query<Client[], GetClientsArgs | void>({
      query: (args) => {
        const party = args?.party ?? getCookie('AltinnPartyUuid');
        const roles = args?.roles?.filter((role) => role?.trim());
        const roleQuery =
          roles && roles.length
            ? `&roles=${roles.map((r) => encodeURIComponent(r)).join('&roles=')}`
            : '';
        return `clients?party=${party}${roleQuery}`;
      },
      keepUnusedDataFor: 5 * 60,
      providesTags: ['clients'],
    }),
    getAgents: builder.query<Agent[], void>({
      query: () => `agents?party=${getCookie('AltinnPartyUuid')}`,
      keepUnusedDataFor: 5 * 60,
      providesTags: ['agents'],
    }),
    getAgentAccessPackages: builder.query<Client[], { to: string; party?: string }>({
      query: ({ to, party = getCookie('AltinnPartyUuid') }) =>
        `agents/accesspackages?party=${party}&to=${to}`,
      keepUnusedDataFor: 5 * 60,
      providesTags: ['agentAccessPackages'],
    }),
    getClientAccessPackages: builder.query<Agent[], { from: string; party?: string }>({
      query: ({ from, party = getCookie('AltinnPartyUuid') }) =>
        `clients/accesspackages?party=${party}&from=${from}`,
      keepUnusedDataFor: 5 * 60,
      providesTags: ['clientAccessPackages'],
    }),
    getAgentResources: builder.query<Client[], { to: string; party?: string }>({
      query: ({ to, party = getCookie('AltinnPartyUuid') }) =>
        `agents/resources?party=${party}&to=${to}`,
      keepUnusedDataFor: 5 * 60,
      providesTags: ['agentResources'],
    }),
    getClientResources: builder.query<Agent[], { from: string; party?: string }>({
      query: ({ from, party = getCookie('AltinnPartyUuid') }) =>
        `clients/resources?party=${party}&from=${from}`,
      keepUnusedDataFor: 5 * 60,
      providesTags: ['clientResources'],
    }),
    // Tags for the four agent delegation mutations are invalidated by useClientAccessDelegation.
    addAgentAccessPackages: builder.mutation<
      DelegationDto[],
      { from: string; to: string; payload: DelegationBatchInput; party?: string }
    >({
      query: ({ from, to, payload, party = getCookie('AltinnPartyUuid') }) => ({
        url: `agents/accesspackages?party=${party}&from=${from}&to=${to}`,
        method: 'POST',
        body: payload,
      }),
    }),
    removeAgentAccessPackages: builder.mutation<
      void,
      { from: string; to: string; payload: DelegationBatchInput; party?: string }
    >({
      query: ({ from, to, payload, party = getCookie('AltinnPartyUuid') }) => ({
        url: `agents/accesspackages?party=${party}&from=${from}&to=${to}`,
        method: 'DELETE',
        body: payload,
      }),
    }),
    addAgentResources: builder.mutation<
      ResourceDelegationDto[],
      { from: string; to: string; payload: ResourceDelegationBatchInput; party?: string }
    >({
      query: ({ from, to, payload, party = getCookie('AltinnPartyUuid') }) => ({
        url: `agents/resources?party=${party}&from=${from}&to=${to}`,
        method: 'POST',
        body: payload,
      }),
    }),
    removeAgentResources: builder.mutation<
      void,
      { from: string; to: string; payload: ResourceDelegationBatchInput; party?: string }
    >({
      query: ({ from, to, payload, party = getCookie('AltinnPartyUuid') }) => ({
        url: `agents/resources?party=${party}&from=${from}&to=${to}`,
        method: 'DELETE',
        body: payload,
      }),
    }),
    removeMyClientAccessPackages: builder.mutation<
      void,
      { provider: string; from: string; payload: DelegationBatchInput }
    >({
      query: ({ provider, from, payload }) => ({
        url: `my/clients?provider=${provider}&from=${from}`,
        method: 'DELETE',
        body: payload,
      }),
      invalidatesTags: ['myClients'],
    }),
    removeMyClientResources: builder.mutation<
      void,
      { provider: string; from: string; payload: ResourceDelegationBatchInput }
    >({
      query: ({ provider, from, payload }) => ({
        url: `my/clients/resources?provider=${provider}&from=${from}`,
        method: 'DELETE',
        body: payload,
      }),
      invalidatesTags: ['myClients'],
    }),
    removeMyClientProvider: builder.mutation<void, { provider: string }>({
      query: ({ provider }) => ({
        url: `my/clientproviders?provider=${provider}`,
        method: 'DELETE',
      }),
      invalidatesTags: ['myClients'],
    }),
    addAgent: builder.mutation<AssignmentDto, AddAgentArgs>({
      query: (args) =>
        args.personInput !== undefined
          ? {
              url: `agents/person?party=${getCookie('AltinnPartyUuid')}`,
              method: 'POST',
              body: JSON.stringify(args.personInput),
            }
          : {
              url: `agents?party=${getCookie('AltinnPartyUuid')}&to=${args.to}`,
              method: 'POST',
            },
      invalidatesTags: ['agents'],
    }),
    removeAgent: builder.mutation<void, { to: string; party?: string }>({
      query: ({ to, party = getCookie('AltinnPartyUuid') }) => ({
        url: `agents?party=${party}&to=${to}`,
        method: 'DELETE',
      }),
      invalidatesTags: ['agents'],
    }),
    /** Deletes the system user itself, with all its client delegations and rights. Used from client administration. */
    deleteSystemUser: builder.mutation<void, { systemUser: string; party?: string }>({
      query: ({ systemUser, party = getCookie('AltinnPartyUuid') }) => ({
        url: `systemuser?party=${party}&systemUser=${systemUser}`,
        method: 'DELETE',
      }),
      invalidatesTags: ['agents'],
      transformErrorResponse: (response: {
        status: string | number;
      }): { status: string | number; data: string } => {
        return { status: response.status, data: new Date().toISOString() };
      },
    }),
  }),
});

export const {
  useGetMyClientsQuery,
  useGetClientsQuery,
  useGetAgentsQuery,
  useGetAgentAccessPackagesQuery,
  useGetClientAccessPackagesQuery,
  useGetAgentResourcesQuery,
  useGetClientResourcesQuery,
  useAddAgentAccessPackagesMutation,
  useRemoveAgentAccessPackagesMutation,
  useAddAgentResourcesMutation,
  useRemoveAgentResourcesMutation,
  useRemoveMyClientAccessPackagesMutation,
  useRemoveMyClientResourcesMutation,
  useRemoveMyClientProviderMutation,
  useAddAgentMutation,
  useRemoveAgentMutation,
  useDeleteSystemUserMutation: useDeleteSystemUserFromClientAdministrationMutation,
} = clientApi;

export type AddAgentAccessPackagesFn = ReturnType<typeof useAddAgentAccessPackagesMutation>[0];
export type RemoveAgentAccessPackagesFn = ReturnType<
  typeof useRemoveAgentAccessPackagesMutation
>[0];
export type AddAgentResourcesFn = ReturnType<typeof useAddAgentResourcesMutation>[0];
export type RemoveAgentResourcesFn = ReturnType<typeof useRemoveAgentResourcesMutation>[0];

export const { endpoints, reducerPath, reducer, middleware } = clientApi;

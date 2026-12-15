import { useMemo } from 'react';
import type { SerializedError } from '@reduxjs/toolkit';
import type { FetchBaseQueryError } from '@reduxjs/toolkit/query';

import { getCookie } from '@/resources/Cookie/CookieMethods';
import { useGetAgentsQuery } from '@/rtk/features/clientApi';
import { useGetRightHoldersQuery } from '@/rtk/features/connectionApi';
import { useGetAgentSystemUsersQuery, useGetSystemUsersQuery } from '@/rtk/features/systemUserApi';

import type { SystemUserType } from '../AddUserForm/recipient';

export interface AvailableSystemUser {
  /*** The system user's id, which is also its party uuid */
  id: string;
  name: string;
  /*** The vendor's system the system user is for */
  systemName: string;
}

export interface AvailableSystemUsers {
  systemUsers: AvailableSystemUser[];
  isLoading: boolean;
  isError: boolean;
  error: FetchBaseQueryError | SerializedError | undefined;
}

/**
 * The reportee's system users of one type that are not yet what the flow adds them as.
 *
 * Agent system users are offered as right holders, so the ones that already are one are left out.
 * Standard system users are offered as agents, so the ones that already are one are left out.
 */
export const useAvailableSystemUsers = (systemUserType: SystemUserType): AvailableSystemUsers => {
  const partyId = getCookie('AltinnPartyId');
  const partyUuid = getCookie('AltinnPartyUuid') || '';
  const isAgentType = systemUserType === 'agent';

  const agentSystemUsers = useGetAgentSystemUsersQuery(partyId, { skip: !isAgentType });
  const rightHolders = useGetRightHoldersQuery(
    {
      partyUuid,
      fromUuid: partyUuid,
      toUuid: '',
      includeAgentConnections: false,
    },
    { skip: !isAgentType || !partyUuid },
  );

  const standardSystemUsers = useGetSystemUsersQuery(partyId, { skip: isAgentType });
  const agents = useGetAgentsQuery(undefined, { skip: isAgentType });

  const systemUsersQuery = isAgentType ? agentSystemUsers : standardSystemUsers;
  const existingQuery = isAgentType ? rightHolders : agents;

  const systemUsers = useMemo(() => {
    if (!systemUsersQuery.data || !existingQuery.data) {
      return [];
    }
    const existingIds = new Set(
      isAgentType
        ? (rightHolders.data ?? []).map((connection) => connection.party.id)
        : (agents.data ?? []).map((agent) => agent.agent.id),
    );
    return systemUsersQuery.data
      .filter((systemUser) => !existingIds.has(systemUser.id))
      .map((systemUser) => ({
        id: systemUser.id,
        name: systemUser.integrationTitle,
        systemName: systemUser.system.name,
      }))
      .sort((a, b) => a.name.localeCompare(b.name));
  }, [isAgentType, systemUsersQuery.data, existingQuery.data, rightHolders.data, agents.data]);

  return {
    systemUsers,
    isLoading: systemUsersQuery.isLoading || existingQuery.isLoading,
    isError: systemUsersQuery.isError || existingQuery.isError,
    error: systemUsersQuery.error ?? existingQuery.error,
  };
};

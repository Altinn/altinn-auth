import { useMemo } from 'react';
import type { SerializedError } from '@reduxjs/toolkit';
import type { FetchBaseQueryError } from '@reduxjs/toolkit/query';

import { getCookie } from '@/resources/Cookie/CookieMethods';
import { useGetAgentsQuery } from '@/rtk/features/clientApi';
import { useGetRightHoldersQuery } from '@/rtk/features/connectionApi';
import { useGetAgentSystemUsersQuery, useGetSystemUsersQuery } from '@/rtk/features/systemUserApi';

import type { SystemUserAddAs } from '../AddUserForm/recipient';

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
 * All of the reportee's system users, standard and agent, that are not yet what the flow adds
 * them as.
 *
 * Adding right holders leaves out the system users that already are one; adding agents leaves out
 * those that already are agents.
 */
export const useAvailableSystemUsers = (addAs: SystemUserAddAs): AvailableSystemUsers => {
  const partyId = getCookie('AltinnPartyId');
  const partyUuid = getCookie('AltinnPartyUuid') || '';
  const isAddingRightHolders = addAs === 'rightHolder';

  const agentSystemUsers = useGetAgentSystemUsersQuery(partyId);
  const standardSystemUsers = useGetSystemUsersQuery(partyId);

  const rightHolders = useGetRightHoldersQuery(
    {
      partyUuid,
      fromUuid: partyUuid,
      toUuid: '',
      includeAgentConnections: false,
    },
    { skip: !isAddingRightHolders || !partyUuid },
  );
  const agents = useGetAgentsQuery(undefined, { skip: isAddingRightHolders });

  const existingIds = useMemo(() => {
    const ids = isAddingRightHolders
      ? rightHolders.data?.map((connection) => connection.party.id)
      : agents.data?.map((agent) => agent.agent.id);
    return ids ? new Set(ids) : undefined;
  }, [isAddingRightHolders, rightHolders.data, agents.data]);

  const systemUsers = useMemo(() => {
    if (!agentSystemUsers.data || !standardSystemUsers.data || !existingIds) {
      return [];
    }
    return [...agentSystemUsers.data, ...standardSystemUsers.data]
      .filter((systemUser) => !existingIds.has(systemUser.id))
      .map((systemUser) => ({
        id: systemUser.id,
        name: systemUser.integrationTitle,
        systemName: systemUser.system.name,
      }))
      .sort((a, b) => a.name.localeCompare(b.name));
  }, [agentSystemUsers.data, standardSystemUsers.data, existingIds]);

  const queries = [
    agentSystemUsers,
    standardSystemUsers,
    isAddingRightHolders ? rightHolders : agents,
  ];

  return {
    systemUsers,
    isLoading: queries.some((query) => query.isLoading),
    isError: queries.some((query) => query.isError),
    error: queries.find((query) => query.error)?.error,
  };
};

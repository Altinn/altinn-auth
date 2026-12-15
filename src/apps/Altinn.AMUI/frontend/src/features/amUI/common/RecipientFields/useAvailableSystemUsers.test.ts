import { renderHook } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { useAvailableSystemUsers } from './useAvailableSystemUsers';

const query = (data: unknown) => ({ data, isLoading: false, isError: false, error: undefined });

const systemUser = (id: string, name: string) => ({
  id,
  integrationTitle: name,
  system: { name: `${name} system` },
});

let agentSystemUsers: unknown;
let standardSystemUsers: unknown;
let rightHolders: unknown;
let agents: unknown;

vi.mock('@/resources/Cookie/CookieMethods', () => ({
  getCookie: (name: string) => (name === 'AltinnPartyUuid' ? 'party-uuid' : '50001'),
}));

vi.mock('@/rtk/features/systemUserApi', () => ({
  useGetAgentSystemUsersQuery: () => agentSystemUsers,
  useGetSystemUsersQuery: () => standardSystemUsers,
}));

vi.mock('@/rtk/features/connectionApi', () => ({
  useGetRightHoldersQuery: () => rightHolders,
}));

vi.mock('@/rtk/features/clientApi', () => ({
  useGetAgentsQuery: () => agents,
}));

beforeEach(() => {
  agentSystemUsers = query([systemUser('agent-1', 'Bravo'), systemUser('agent-2', 'Alfa')]);
  standardSystemUsers = query([systemUser('std-1', 'Charlie'), systemUser('std-2', 'Delta')]);
  rightHolders = query([{ party: { id: 'agent-1' } }, { party: { id: 'std-1' } }]);
  agents = query([{ agent: { id: 'std-2' } }]);
});

describe('useAvailableSystemUsers', () => {
  it('offers the agent system users that are not right holders yet', () => {
    const { result } = renderHook(() => useAvailableSystemUsers('agent'));

    expect(result.current.systemUsers).toEqual([
      { id: 'agent-2', name: 'Alfa', systemName: 'Alfa system' },
    ]);
  });

  it('offers the standard system users that are not agents yet', () => {
    const { result } = renderHook(() => useAvailableSystemUsers('standard'));

    expect(result.current.systemUsers).toEqual([
      { id: 'std-1', name: 'Charlie', systemName: 'Charlie system' },
    ]);
  });

  // Listing every system user before the existing ones are known would offer some twice.
  it('offers none until it knows who is already added', () => {
    rightHolders = { ...query(undefined), isLoading: true };
    const { result } = renderHook(() => useAvailableSystemUsers('agent'));

    expect(result.current.systemUsers).toEqual([]);
    expect(result.current.isLoading).toBe(true);
  });
});

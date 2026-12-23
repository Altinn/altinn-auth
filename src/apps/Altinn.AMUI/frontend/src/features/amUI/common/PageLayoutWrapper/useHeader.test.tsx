import { renderHook } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { useHeader } from './useHeader';

const USER_UUID = '0b1c2d3e-4f50-6172-8394-a5b6c7d8e9f0';

const queries = vi.hoisted((): Record<string, { data: unknown; isLoading: boolean }> => ({}));

vi.mock('@/rtk/features/userInfoApi', () => ({
  useGetReporteeQuery: () => queries.reportee,
  useGetUserProfileQuery: () => queries.userProfile,
  useGetReporteeListForAuthorizedUserQuery: () => queries.reporteeList,
  useGetFavoriteActorUuidsQuery: () => queries.favorites,
  useAddFavoriteActorUuidMutation: () => [vi.fn()],
  useRemoveFavoriteActorUuidMutation: () => [vi.fn()],
  useUpdateShowDeletedMutation: () => [vi.fn()],
}));

vi.mock('@/rtk/features/settingsApi', () => ({
  useUpdateSelectedLanguageMutation: () => [vi.fn()],
}));

vi.mock('@/resources/hooks/useLanguageCode', () => ({
  useLanguageCode: () => 'nb',
}));

vi.mock('./useGlobalMenu', () => ({
  useGlobalMenu: () => ({ globalMenu: {}, desktopMenu: {}, mobileMenu: {} }),
}));

const loaded = (data: unknown) => ({ data, isLoading: false });
const loading = { data: undefined, isLoading: true };

const getAccountSelector = () =>
  renderHook(() => useHeader({})).result.current.header.accountSelector;

describe('useHeader account selector', () => {
  beforeEach(() => {
    Object.assign(queries, {
      reportee: loaded({ id: USER_UUID }),
      userProfile: loaded({ uuid: USER_UUID }),
      reporteeList: loaded([{ partyUuid: USER_UUID, name: 'Test User', type: 'Person' }]),
      favorites: loaded([]),
    });
  });

  it('shows the current account when everything is loaded', () => {
    const accountSelector = getAccountSelector();

    expect(accountSelector?.loading).toBe(false);
    expect(accountSelector?.accountMenu.currentAccount?.id).toBe(USER_UUID);
  });

  // Not loading and without a current account, the header shows the login button.
  it.each(['reportee', 'userProfile', 'reporteeList', 'favorites'])(
    'is loading while only %s is loading',
    (query) => {
      queries[query] = loading;

      expect(getAccountSelector()?.loading).toBe(true);
    },
  );
});

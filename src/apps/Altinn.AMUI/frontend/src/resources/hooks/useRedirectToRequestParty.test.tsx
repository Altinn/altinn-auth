import type { ReactNode } from 'react';
import { renderHook } from '@testing-library/react';
import { MemoryRouter, useLocation } from 'react-router';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import type * as ChangeReporteeUtils from '@/resources/utils/changeReporteeUtils';

import {
  PARTY_SWITCH_ATTEMPTED_PARAM,
  useRedirectToRequestParty,
} from './useRedirectToRequestParty';

const { redirectMock, cookieValue } = vi.hoisted(() => ({
  redirectMock: vi.fn(),
  cookieValue: { current: '' },
}));

vi.mock('@/resources/Cookie/CookieMethods', () => ({
  getCookie: () => cookieValue.current,
}));

vi.mock('@/resources/utils/changeReporteeUtils', async (importOriginal) => ({
  ...(await importOriginal<typeof ChangeReporteeUtils>()),
  redirectToChangeReporteeAndRedirect: redirectMock,
}));

const ACTIVE_PARTY = '0b1c2d3e-4f50-6172-8394-a5b6c7d8e9f0';
const REQUEST_PARTY = 'f0e9d8c7-b6a5-4938-8271-605f4e3d2c1b';

const wrapperAt = (initialEntry: string) => {
  const Wrapper = ({ children }: { children: ReactNode }) => (
    <MemoryRouter initialEntries={[initialEntry]}>{children}</MemoryRouter>
  );
  return Wrapper;
};

const render = (requestPartyUuid: string | undefined, url = '/consent/request?id=123') =>
  renderHook(
    () => ({ result: useRedirectToRequestParty(requestPartyUuid), location: useLocation() }),
    { wrapper: wrapperAt(url) },
  );

describe('useRedirectToRequestParty', () => {
  beforeEach(() => {
    redirectMock.mockClear();
    cookieValue.current = ACTIVE_PARTY;
  });

  it('redirects once, with the loop-guard marker on the return url, when parties differ', () => {
    const { result } = render(REQUEST_PARTY);

    expect(result.current.result).toMatchObject({
      isChangingParty: true,
      hasPartySwitchFailed: false,
    });
    expect(redirectMock).toHaveBeenCalledTimes(1);
    const [partyUuid, goTo] = redirectMock.mock.calls[0] as [string, string];
    expect(partyUuid).toBe(REQUEST_PARTY);
    expect(new URL(goTo).searchParams.get(PARTY_SWITCH_ATTEMPTED_PARAM)).toBe('1');
  });

  it('treats uuids that differ only in casing as the same party', () => {
    cookieValue.current = REQUEST_PARTY.toUpperCase();
    const { result } = render(REQUEST_PARTY);

    expect(result.current.result).toMatchObject({
      isChangingParty: false,
      hasPartySwitchFailed: false,
    });
    expect(redirectMock).not.toHaveBeenCalled();
  });

  it('does not redirect again when a switch was already attempted and still mismatches', () => {
    const { result } = render(
      REQUEST_PARTY,
      `/consent/request?id=123&${PARTY_SWITCH_ATTEMPTED_PARAM}=1`,
    );

    expect(result.current.result).toMatchObject({
      isChangingParty: false,
      hasPartySwitchFailed: true,
    });
    expect(redirectMock).not.toHaveBeenCalled();
  });

  it('removes the marker from the url once the switch has succeeded', () => {
    cookieValue.current = REQUEST_PARTY;
    const { result } = render(
      REQUEST_PARTY,
      `/consent/request?id=123&${PARTY_SWITCH_ATTEMPTED_PARAM}=1`,
    );

    expect(result.current.result.hasPartySwitchFailed).toBe(false);
    expect(result.current.location.search).toBe('?id=123');
    expect(redirectMock).not.toHaveBeenCalled();
  });

  it('does nothing when no request party is given (skipPartyRedirect)', () => {
    const { result } = render(
      undefined,
      `/consent/request?id=123&${PARTY_SWITCH_ATTEMPTED_PARAM}=1`,
    );

    expect(result.current.result).toMatchObject({
      isChangingParty: false,
      hasPartySwitchFailed: false,
    });
    expect(redirectMock).not.toHaveBeenCalled();
  });
});

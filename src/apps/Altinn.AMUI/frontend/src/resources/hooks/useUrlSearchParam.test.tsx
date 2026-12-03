import type { ReactNode } from 'react';
import { act, renderHook } from '@testing-library/react';
import { MemoryRouter, useLocation } from 'react-router';
import { describe, expect, it } from 'vitest';

import { useUrlSearchParam, useUrlSearchParamList } from './useUrlSearchParam';
import { useWithReturnTo } from './useBackUrl';
import { useTabState } from './useTabState';

const wrapperAt = (initialEntry: string) => {
  const Wrapper = ({ children }: { children: ReactNode }) => (
    <MemoryRouter initialEntries={[initialEntry]}>{children}</MemoryRouter>
  );
  return Wrapper;
};

const urlOf = (location: ReturnType<typeof useLocation>) =>
  `${location.pathname}${location.search}${location.hash}`;

describe('useUrlSearchParam', () => {
  it('reads the value from the URL and writes it back, keeping path, other params and hash', () => {
    const { result } = renderHook(
      () => ({ param: useUrlSearchParam('search'), location: useLocation() }),
      { wrapper: wrapperAt('/poa-overview?other=1&search=skatt#singleRights') },
    );

    expect(result.current.param[0]).toBe('skatt');

    act(() => result.current.param[1]('mva'));
    expect(urlOf(result.current.location)).toBe('/poa-overview?other=1&search=mva#singleRights');

    act(() => result.current.param[1](''));
    expect(urlOf(result.current.location)).toBe('/poa-overview?other=1#singleRights');
  });

  it('keeps the value in component state when disabled', () => {
    const { result } = renderHook(
      () => ({ param: useUrlSearchParam('search', false), location: useLocation() }),
      { wrapper: wrapperAt('/users?search=ignored') },
    );

    expect(result.current.param[0]).toBe('');

    act(() => result.current.param[1]('ola'));
    expect(result.current.param[0]).toBe('ola');
    expect(urlOf(result.current.location)).toBe('/users?search=ignored');
  });
});

describe('useUrlSearchParamList', () => {
  it('reads and writes a repeated parameter', () => {
    const { result } = renderHook(
      () => ({ param: useUrlSearchParamList('org'), location: useLocation() }),
      { wrapper: wrapperAt('/poa-overview?org=skd&org=nav') },
    );

    expect(result.current.param[0]).toEqual(['skd', 'nav']);

    act(() => result.current.param[1](['brg']));
    expect(urlOf(result.current.location)).toBe('/poa-overview?org=brg');

    act(() => result.current.param[1]([]));
    expect(urlOf(result.current.location)).toBe('/poa-overview');
  });
});

describe('useWithReturnTo', () => {
  it('adds the current location as returnTo when it has query parameters', () => {
    const { result } = renderHook(() => useWithReturnTo(), {
      wrapper: wrapperAt('/poa-overview?search=skatt#singleRights'),
    });

    expect(result.current('/poa-overview/service/abc')).toBe(
      `/poa-overview/service/abc?returnTo=${encodeURIComponent('/poa-overview?search=skatt#singleRights')}`,
    );
    expect(result.current('/poa-overview/access-package/1?parentTab=packages')).toBe(
      `/poa-overview/access-package/1?parentTab=packages&returnTo=${encodeURIComponent('/poa-overview?search=skatt#singleRights')}`,
    );
  });

  it('leaves the link unchanged without query parameters', () => {
    const { result } = renderHook(() => useWithReturnTo(), {
      wrapper: wrapperAt('/poa-overview#singleRights'),
    });

    expect(result.current('/poa-overview/service/abc')).toBe('/poa-overview/service/abc');
  });
});

describe('useTabState', () => {
  const tabs = ['users', 'clients'];

  it('drops resetParams when the tab changes', () => {
    const resetParams = ['search', 'role'];
    const { result } = renderHook(
      () => ({
        tab: useTabState({ tabs, defaultTab: 'users', resetParams }),
        location: useLocation(),
      }),
      { wrapper: wrapperAt('/clientadministration?search=ola&role=revisor&keep=1') },
    );

    act(() => result.current.tab[1]('clients'));
    expect(urlOf(result.current.location)).toBe('/clientadministration?keep=1#clients');
  });

  it('keeps all params without resetParams', () => {
    const { result } = renderHook(
      () => ({ tab: useTabState({ tabs, defaultTab: 'users' }), location: useLocation() }),
      { wrapper: wrapperAt('/clientadministration?search=ola') },
    );

    act(() => result.current.tab[1]('clients'));
    expect(urlOf(result.current.location)).toBe('/clientadministration?search=ola#clients');
  });
});

import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { RequestPageLayout } from './RequestPageLayout';

const { hookState } = vi.hoisted(() => ({
  hookState: {
    current: { partyUuid: '', isChangingParty: false, hasPartySwitchFailed: false },
  },
}));

vi.mock('@/resources/hooks/useRedirectToRequestParty', () => ({
  useRedirectToRequestParty: () => hookState.current,
}));

vi.mock('../PageLayoutWrapper/useHeader', () => ({
  useHeader: () => ({ header: {} }),
}));

const ACTIVE_PARTY = '0b1c2d3e-4f50-6172-8394-a5b6c7d8e9f0';
const REQUEST_PARTY = 'f0e9d8c7-b6a5-4938-8271-605f4e3d2c1b';

const renderLayout = (props: Partial<React.ComponentProps<typeof RequestPageLayout>> = {}) =>
  render(
    <MemoryRouter>
      <RequestPageLayout
        account={{ name: 'Party', color: 'company' }}
        isLoading={false}
        heading={<h1>Request heading</h1>}
        body={<p>Request body</p>}
        {...props}
      />
    </MemoryRouter>,
  );

describe('RequestPageLayout party gate', () => {
  beforeEach(() => {
    hookState.current = {
      partyUuid: ACTIVE_PARTY,
      isChangingParty: false,
      hasPartySwitchFailed: false,
    };
  });

  it('shows the request when the active party is the request party (any casing)', () => {
    renderLayout({ requestPartyUuid: ACTIVE_PARTY.toUpperCase() });

    expect(screen.getByText('Request body')).toBeInTheDocument();
  });

  it('keeps the request hidden while the active party differs from the request party', () => {
    hookState.current = { ...hookState.current, isChangingParty: true };
    renderLayout({ requestPartyUuid: REQUEST_PARTY });

    expect(screen.queryByText('Request body')).not.toBeInTheDocument();
  });

  it('keeps the request hidden while the request party is not yet known', () => {
    renderLayout({ requestPartyUuid: undefined });

    expect(screen.queryByText('Request body')).not.toBeInTheDocument();
  });

  it('shows an error instead of the request when the party switch failed', () => {
    hookState.current = { ...hookState.current, hasPartySwitchFailed: true };
    renderLayout({ requestPartyUuid: REQUEST_PARTY });

    expect(screen.queryByText('Request body')).not.toBeInTheDocument();
    expect(screen.getByText('common.change_party_failed')).toBeInTheDocument();
  });

  it('shows the request for another party when skipPartyRedirect is set', () => {
    renderLayout({ requestPartyUuid: REQUEST_PARTY, skipPartyRedirect: true });

    expect(screen.getByText('Request body')).toBeInTheDocument();
  });
});

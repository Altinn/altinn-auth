import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import type { PartyEntity } from '@/dataObjects/dtos/Party';
import type { ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';

import type { ResourceInfoProps } from '../../common/DelegationModal/SingleRights/ResourceInfo';

import { RequestResourceDetail } from './RequestResourceDetail';

vi.mock('react-i18next', () => ({ useTranslation: () => ({ t: (key: string) => key }) }));
vi.mock('lottie-react', () => ({ Lottie: () => null }));

// Stands in for the service view: the buttons report a choice of rights as the real one does
vi.mock('../../common/DelegationModal/SingleRights/ResourceInfo', () => ({
  ResourceInfo: ({ onApprovalSelectionChange }: ResourceInfoProps) => (
    <>
      <span>{onApprovalSelectionChange ? 'rights can be chosen' : 'rights are fixed'}</span>
      <button
        onClick={() => onApprovalSelectionChange?.({ rightKeys: ['read'], isAdjusted: true })}
      >
        choose read
      </button>
      <button onClick={() => onApprovalSelectionChange?.({ rightKeys: [], isAdjusted: true })}>
        choose nothing
      </button>
      <button onClick={() => onApprovalSelectionChange?.({ rightKeys: [], isAdjusted: false })}>
        has everything asked for
      </button>
    </>
  ),
}));

// Stands in for the provider: shows who it names as the one who gets the rights
vi.mock('../../common/PartyRepresentationContext/PartyRepresentationContext', () => ({
  usePartyRepresentation: () => ({ actingParty: { id: 'approver' } }),
  PartyRepresentationProvider: ({
    children,
    fromPartyUuid,
    toPartyOverride,
  }: {
    children: React.ReactNode;
    fromPartyUuid: string;
    toPartyOverride: PartyEntity;
  }) => (
    <div>
      <span>{`from ${fromPartyUuid} to ${toPartyOverride.name}`}</span>
      {children}
    </div>
  ),
}));

const resource = { identifier: 'service', title: 'Tjeneste' } as ServiceResource;
const requester = { id: 'requester', name: 'Kari Nordmann' } as PartyEntity;
const onApprove = vi.fn();

const renderDetail = (props: Partial<React.ComponentProps<typeof RequestResourceDetail>> = {}) =>
  render(
    <RequestResourceDetail
      resource={resource}
      toPartyName='Kari Nordmann'
      onApprove={onApprove}
      canAdjustRights
      requester={requester}
      {...props}
    />,
  );

const approveButton = () => screen.getByRole('button', { name: 'request_page.approve_request' });

beforeEach(() => vi.clearAllMocks());

describe('RequestResourceDetail', () => {
  it('approves what was asked for when the rights are not changed', async () => {
    renderDetail();
    await userEvent.click(approveButton());

    expect(onApprove).toHaveBeenCalledWith(undefined);
  });

  it('approves with the chosen rights when they differ from what was asked for', async () => {
    renderDetail();
    await userEvent.click(screen.getByRole('button', { name: 'choose read' }));
    await userEvent.click(
      screen.getByRole('button', { name: 'request_page.approve_with_adjustments' }),
    );

    expect(onApprove).toHaveBeenCalledWith(['read']);
  });

  it('cannot approve when no right is chosen', async () => {
    renderDetail();
    await userEvent.click(screen.getByRole('button', { name: 'choose nothing' }));

    expect(
      screen.getByRole('button', { name: 'request_page.approve_with_adjustments' }),
    ).toBeDisabled();
  });

  it('approves what was asked for when the one who asks already has it', async () => {
    renderDetail();
    await userEvent.click(screen.getByRole('button', { name: 'has everything asked for' }));
    await userEvent.click(approveButton());

    expect(onApprove).toHaveBeenCalledWith(undefined);
  });

  it('names the one who asks as the one who gets the rights', () => {
    renderDetail();

    expect(screen.getByText('from approver to Kari Nordmann')).toBeInTheDocument();
  });

  it('keeps naming the one who asks once the request is handled', () => {
    renderDetail({ processedStatus: 'approved' });

    expect(screen.getByText('from approver to Kari Nordmann')).toBeInTheDocument();
  });

  it('does not let the rights be chosen without the feature', () => {
    renderDetail({ canAdjustRights: false });

    expect(screen.getByText('rights are fixed')).toBeInTheDocument();
    expect(screen.queryByText(/^from approver/)).not.toBeInTheDocument();
  });

  it('does not let the rights be chosen once the request is handled', () => {
    renderDetail({ processedStatus: 'approved' });

    expect(screen.getByText('rights are fixed')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /request_page\.approve/ })).not.toBeInTheDocument();
  });
});

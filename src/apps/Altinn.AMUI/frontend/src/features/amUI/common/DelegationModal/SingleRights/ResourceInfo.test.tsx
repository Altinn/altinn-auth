import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import type { RequestDto } from '@/rtk/features/requestApi';
import type { ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';

import { DelegationAction } from '../EditModal';
import type { ApprovalSelection, HandledRights } from '../utils/rightsUtils';

import { ResourceInfo } from './ResourceInfo';

const createRequest = vi.fn();
const createRequestV2 = vi.fn();
const updateRequest = vi.fn();
const openSnackbar = vi.fn();

const resource = {
  identifier: 'service',
  title: 'Tjeneste',
  delegable: true,
} as ServiceResource;

const rightsMeta = ['read', 'write', 'sign'].map((key) => ({ key, name: key }));

let sentRequests: RequestDto[];
let resourcesWithAccess: unknown[];
let resourceRights: unknown;
let resourceRightsLoading: boolean;
let delegationCheck: unknown;
let delegationCheckFailed: boolean;

// DelegationAction comes from EditModal, which drags in the loading animation.
vi.mock('lottie-react', () => ({ Lottie: () => null }));

vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>) =>
    options ? `${key} ${JSON.stringify(options)}` : key;
  return { useTranslation: () => ({ t }), Trans: ({ i18nKey }: { i18nKey: string }) => i18nKey };
});

vi.mock('@altinn/altinn-components', async () => {
  const actual = await vi.importActual('@altinn/altinn-components');
  return { ...actual, useSnackbar: () => ({ openSnackbar }) };
});

vi.mock('../../PartyRepresentationContext/PartyRepresentationContext', () => {
  const user = { id: 'user', name: 'Ola Nordmann' };
  const org = { id: 'org', name: 'Diskret Nær Tiger AS' };
  return {
    usePartyRepresentation: () => ({ actingParty: user, fromParty: org, toParty: user }),
  };
});

vi.mock('@/rtk/features/requestApi', () => ({
  useGetSentRequestsQuery: () => ({ data: sentRequests }),
  useGetSentResourceRequestsV2Query: () => ({ data: sentRequests }),
  useCreateResourceRequestMutation: () => [createRequest],
  useCreateResourceRequestV2Mutation: () => [createRequestV2],
  useUpdateResourceRequestMutation: () => [updateRequest],
  useWithdrawRequestMutation: () => [vi.fn()],
}));

vi.mock('@/rtk/features/singleRights/singleRightsApi', () => ({
  useGetSingleRightsForRightholderQuery: () => ({ data: resourcesWithAccess }),
  useGetResourceRightsQuery: () => ({ data: resourceRights, isLoading: resourceRightsLoading }),
  useGetResourceRightsMetaQuery: () => ({ data: rightsMeta }),
  useDelegationCheckQuery: () => ({ data: delegationCheck, isError: delegationCheckFailed }),
}));

vi.mock('@/resources/hooks/useDelegateRights', () => ({ useDelegateRights: () => vi.fn() }));
vi.mock('@/resources/hooks/useUpdateResource', () => ({ useUpdateResource: () => vi.fn() }));
vi.mock('@/resources/hooks/useRevokeResource', () => ({ useRevokeResource: () => vi.fn() }));
vi.mock('../../RevokeConfirmation', () => ({
  useRevokeConfirmation: () => ({ confirmRevoke: vi.fn(), revokeConfirmationDialog: null }),
  useCanRedelegateResource: () => ({ canRedelegateResource: vi.fn() }),
}));

vi.mock('../../StatusSection/StatusSection', () => ({ StatusSection: () => null }));
vi.mock('../../ResourcePackages/ResourcePackages', () => ({ ResourcePackages: () => null }));
vi.mock('../LastModifiedInfo', () => ({ LastModifiedInfo: () => null }));
vi.mock('./ResourceAlert', () => ({ ResourceAlert: () => <span>resource alert</span> }));

const pendingRequest = (requestedRightKeys?: string[]) =>
  ({
    id: 'request',
    status: 'Pending',
    resourceId: 'service',
    to: { id: 'org' },
    requestedRightKeys,
  }) as RequestDto;

const giveAccessTo = (...rightKeys: string[]) => {
  resourcesWithAccess = [{ resource, permissions: [] }];
  resourceRights = {
    directRights: rightKeys.map((key) => ({ right: { key }, permissions: [] })),
    indirectRights: [],
  };
};

const renderRequest = async () => {
  render(
    <ResourceInfo
      resource={resource}
      availableActions={[DelegationAction.REQUEST]}
    />,
  );
  await userEvent.click(screen.getByRole('button', { name: /delegation_modal\.actions\./ }));
};

const toggle = (name: string) => userEvent.click(screen.getByRole('checkbox', { name }));
const requestButton = () => screen.getByRole('button', { name: 'common.request_poa' });
const updateButton = () =>
  screen.getByRole('button', { name: 'delegation_modal.request.update_request' });

beforeEach(() => {
  vi.clearAllMocks();
  sentRequests = [];
  resourcesWithAccess = [];
  resourceRights = undefined;
  resourceRightsLoading = false;
  delegationCheck = undefined;
  delegationCheckFailed = false;
  window.featureFlags = { ...window.featureFlags, enableRequestRightKeys: true };
  [createRequest, createRequestV2, updateRequest].forEach((mutation) =>
    mutation.mockReturnValue({ unwrap: () => Promise.resolve() }),
  );
});

describe('ResourceInfo when requesting access', () => {
  it('requests the whole resource when every right is checked', async () => {
    await renderRequest();
    await userEvent.click(requestButton());

    expect(createRequestV2).toHaveBeenCalledWith(
      expect.objectContaining({ resource: 'service', rightKeys: undefined }),
    );
  });

  it('requests only the checked rights', async () => {
    await renderRequest();
    await toggle('sign');
    await userEvent.click(requestButton());

    expect(createRequestV2).toHaveBeenCalledWith(
      expect.objectContaining({ rightKeys: ['read', 'write'] }),
    );
  });

  it('cannot be sent without any rights', async () => {
    await renderRequest();
    await toggle('read');
    await toggle('write');
    await toggle('sign');

    expect(requestButton()).toBeDisabled();
  });

  it('uses the old request without the feature flag', async () => {
    window.featureFlags.enableRequestRightKeys = false;
    await renderRequest();
    await toggle('sign');
    await userEvent.click(requestButton());

    expect(createRequest).toHaveBeenCalledWith(expect.objectContaining({ resource: 'service' }));
    expect(createRequestV2).not.toHaveBeenCalled();
  });

  it('explains that a chosen right cannot be requested', async () => {
    createRequestV2.mockReturnValue({
      unwrap: vi.fn().mockRejectedValue({
        status: 400,
        data: { validationErrors: [{ code: 'AM.VLD-00055' }] },
      }),
    });
    await renderRequest();
    await userEvent.click(requestButton());

    await waitFor(() =>
      expect(openSnackbar).toHaveBeenCalledWith({
        message: 'delegation_modal.request.invalid_rights_error',
        color: 'danger',
      }),
    );
  });

  describe('with a pending request', () => {
    it('checks only the requested rights', async () => {
      sentRequests = [pendingRequest(['read'])];
      await renderRequest();

      expect(screen.getByRole('checkbox', { name: 'read' })).toBeChecked();
      expect(screen.getByRole('checkbox', { name: 'write' })).not.toBeChecked();
    });

    it('checks every right when the whole resource is requested', async () => {
      sentRequests = [pendingRequest()];
      await renderRequest();

      screen.getAllByRole('checkbox').forEach((chip) => expect(chip).toBeChecked());
      expect(updateButton()).toBeDisabled();
    });

    it('can be updated only after a change', async () => {
      sentRequests = [pendingRequest(['read'])];
      await renderRequest();
      expect(updateButton()).toBeDisabled();

      await toggle('write');
      await userEvent.click(updateButton());

      expect(updateRequest).toHaveBeenCalledWith({
        party: 'user',
        id: 'request',
        rightKeys: ['read', 'write'],
      });
    });

    it('shows the update as loading on the update button only', async () => {
      updateRequest.mockReturnValue({ unwrap: () => new Promise(() => {}) });
      sentRequests = [pendingRequest(['read'])];
      await renderRequest();
      await toggle('write');
      await userEvent.click(updateButton());

      expect(updateButton()).toHaveAttribute('aria-busy', 'true');
      expect(
        screen.getByRole('button', { name: 'delegation_modal.request.delete_request' }),
      ).not.toHaveAttribute('aria-busy', 'true');
    });

    it('does not blame the chosen rights when the update fails for another reason', async () => {
      updateRequest.mockReturnValue({ unwrap: vi.fn().mockRejectedValue({ status: 400 }) });
      sentRequests = [pendingRequest(['read'])];
      await renderRequest();
      await toggle('write');
      await userEvent.click(updateButton());

      await waitFor(() =>
        expect(openSnackbar).toHaveBeenCalledWith({
          message: 'delegation_modal.request.update_request_error {"resource":"Tjeneste"}',
          color: 'danger',
        }),
      );
    });

    it('cannot be updated without a change when a requested right is already given', async () => {
      giveAccessTo('read');
      sentRequests = [pendingRequest(['read', 'write'])];
      await renderRequest();

      expect(updateButton()).toBeDisabled();
    });
  });

  describe('when the user already has some of the rights', () => {
    beforeEach(() => giveAccessTo('read'));

    it('offers a request only after a new right is checked, and leaves out the given ones', async () => {
      await renderRequest();
      expect(screen.queryByRole('button', { name: 'common.request_poa' })).not.toBeInTheDocument();

      await toggle('write');
      await userEvent.click(requestButton());

      expect(createRequestV2).toHaveBeenCalledWith(
        expect.objectContaining({ rightKeys: ['write'] }),
      );
    });

    it('does not let the given rights be unchecked', async () => {
      await renderRequest();
      await toggle('read');

      // The summary is read instead of the checkbox, which jsdom unchecks when the popover cancels the click
      expect(
        screen.getByText('delegation_modal.actions.partial_access {"count":1,"total":3}'),
      ).toBeInTheDocument();
    });
  });
});

describe('ResourceInfo for a handled request', () => {
  const renderHandled = async (handledRights: HandledRights) => {
    // The one who approved can give every right, which must not decide what is shown
    delegationCheck = rightsMeta.map((right) => ({ right, result: true, reasonCodes: [] }));
    render(
      <ResourceInfo
        resource={resource}
        toPartyName='Kari Nordmann'
        availableActions={[DelegationAction.APPROVE]}
        handledRights={handledRights}
      />,
    );
    await userEvent.click(screen.getByRole('button', { name: /delegation_modal\.actions\./ }));
  };

  it('checks only the rights that were given', async () => {
    await renderHandled({ outcome: 'given', rightKeys: ['read'] });

    expect(screen.getByRole('checkbox', { name: 'read' })).toBeChecked();
    expect(screen.getByRole('checkbox', { name: 'write' })).not.toBeChecked();
    expect(screen.getByRole('checkbox', { name: 'sign' })).not.toBeChecked();
    expect(screen.getByText('delegation_modal.name_received')).toBeInTheDocument();
    expect(
      screen.getByText('delegation_modal.actions.given_action_description'),
    ).toBeInTheDocument();
  });

  it('checks the rights that were asked for when the request was rejected', async () => {
    await renderHandled({ outcome: 'requested', rightKeys: ['read', 'write'] });

    expect(screen.getByRole('checkbox', { name: 'read' })).toBeChecked();
    expect(screen.getByRole('checkbox', { name: 'write' })).toBeChecked();
    expect(screen.getByRole('checkbox', { name: 'sign' })).not.toBeChecked();
    expect(screen.getByText('delegation_modal.name_requested')).toBeInTheDocument();
  });

  // An approval makes what the receiver has be read again, which must not hide what was given
  it('shows the rights that were given while what the receiver has is being read', async () => {
    resourcesWithAccess = [{ resource, permissions: [] }];
    resourceRightsLoading = true;
    await renderHandled({ outcome: 'given', rightKeys: ['read'] });

    expect(screen.getByRole('checkbox', { name: 'read' })).toBeChecked();
  });

  it('checks every right when the whole service was asked for', async () => {
    await renderHandled({ outcome: 'requested', rightKeys: null });

    screen.getAllByRole('checkbox').forEach((chip) => expect(chip).toBeChecked());
  });

  it('does not let the rights be changed', async () => {
    await renderHandled({ outcome: 'given', rightKeys: ['read'] });
    await toggle('write');

    // The summary is read instead of the checkbox, which jsdom checks when the popover cancels the click
    expect(
      screen.getByText('delegation_modal.actions.partial_access {"count":1,"total":3}'),
    ).toBeInTheDocument();
  });
});

describe('ResourceInfo for a request to approve', () => {
  const onSelectionChange = vi.fn<(selection: ApprovalSelection) => void>();
  const lastSelection = () => onSelectionChange.mock.lastCall?.[0];

  const renderApprove = async (
    requestedRightKeys?: string[] | null,
    canAdjust = true,
    cannotGive: string[] = [],
  ) => {
    delegationCheck = rightsMeta.map((right) => ({
      right,
      result: !cannotGive.includes(right.key),
      reasonCodes: cannotGive.includes(right.key) ? ['MissingRoleAccess'] : [],
    }));
    render(
      <ResourceInfo
        resource={resource}
        toPartyName='Kari Nordmann'
        availableActions={[DelegationAction.APPROVE]}
        requestedRightKeys={requestedRightKeys}
        onApprovalSelectionChange={canAdjust ? onSelectionChange : undefined}
      />,
    );
    await userEvent.click(screen.getByRole('button', { name: /delegation_modal\.actions\./ }));
  };

  it('checks only the rights that are asked for', async () => {
    await renderApprove(['read']);

    expect(screen.getByRole('checkbox', { name: 'read' })).toBeChecked();
    expect(screen.getByRole('checkbox', { name: 'write' })).not.toBeChecked();
    expect(
      screen.getByText('delegation_modal.actions.approve_select_action_description'),
    ).toBeInTheDocument();
    expect(lastSelection()).toEqual({ rightKeys: ['read'], isAdjusted: false });
  });

  it('checks every right when the whole service is asked for', async () => {
    await renderApprove();

    screen.getAllByRole('checkbox').forEach((chip) => expect(chip).toBeChecked());
    expect(lastSelection()).toEqual({ rightKeys: ['read', 'write', 'sign'], isAdjusted: false });
  });

  // The backend sends null, not an empty list, for a request for the whole service
  it('checks every right when the rights asked for are null', async () => {
    await renderApprove(null);

    screen.getAllByRole('checkbox').forEach((chip) => expect(chip).toBeChecked());
    expect(lastSelection()).toEqual({ rightKeys: ['read', 'write', 'sign'], isAdjusted: false });

    await toggle('sign');

    expect(lastSelection()).toEqual({ rightKeys: ['read', 'write'], isAdjusted: true });
  });

  it('tells which rights the approver chooses, and that they differ from what was asked for', async () => {
    await renderApprove(['read']);
    await toggle('write');

    expect(lastSelection()).toEqual({ rightKeys: ['read', 'write'], isAdjusted: true });

    await toggle('write');

    expect(lastSelection()).toEqual({ rightKeys: ['read'], isAdjusted: false });
  });

  it('counts fewer rights than the whole service as an adjustment', async () => {
    await renderApprove();
    await toggle('sign');

    expect(lastSelection()).toEqual({ rightKeys: ['read', 'write'], isAdjusted: true });
  });

  // Without an answer no right can be chosen. That must not be read as choosing none, which would
  // stop a request from being approved as it was asked for
  it('tells nothing about the rights when the lookup of what the approver can give failed', () => {
    delegationCheckFailed = true;
    render(
      <ResourceInfo
        resource={resource}
        toPartyName='Kari Nordmann'
        availableActions={[DelegationAction.APPROVE]}
        requestedRightKeys={['read']}
        onApprovalSelectionChange={onSelectionChange}
      />,
    );

    expect(screen.getByText('resource alert')).toBeInTheDocument();
    expect(onSelectionChange).not.toHaveBeenCalled();
  });

  describe('when the approver cannot give every right', () => {
    const warning = 'delegation_modal.service_error.approve_partly_heading';

    it('warns, and lets the rest be given as an adjustment, when a right that is asked for cannot be given', async () => {
      await renderApprove(['read', 'sign'], true, ['sign']);

      expect(screen.getAllByText(warning).length).toBeGreaterThan(0);
      expect(
        screen.getByText('delegation_modal.service_error.approve_partly_adjusted'),
      ).toBeInTheDocument();
      // The rights are shown with the warning, not replaced by the alert for missing rights
      expect(screen.queryByText('resource alert')).not.toBeInTheDocument();
      expect(screen.getByRole('checkbox', { name: 'read' })).toBeChecked();
      expect(screen.queryByRole('checkbox', { name: 'sign' })).not.toBeInTheDocument();
      expect(lastSelection()).toEqual({ rightKeys: ['read'], isAdjusted: true });
    });

    it('names the rights that are asked for apart from the others that cannot be given', async () => {
      await renderApprove(['read', 'sign'], true, ['sign', 'write']);

      const listUnder = (header: string) => screen.getByText(header).nextElementSibling;
      expect(listUnder('delegation_modal.actions.cannot_give_requested_header')).toHaveTextContent(
        /^sign$/,
      );
      expect(listUnder('delegation_modal.actions.cannot_give_other_header')).toHaveTextContent(
        /^write$/,
      );
      expect(
        screen.queryByText('delegation_modal.actions.cannot_give_header'),
      ).not.toBeInTheDocument();
    });

    // Access Management counts every right the approver can give as the whole service
    it('warns without calling it an adjustment when the whole service is asked for', async () => {
      await renderApprove(null, true, ['sign']);

      expect(screen.getAllByText(warning).length).toBeGreaterThan(0);
      expect(
        screen.getByText('delegation_modal.service_error.approve_partly_whole_service'),
      ).toBeInTheDocument();
      // Every right is asked for, so the ones that cannot be given are all named as asked for
      expect(
        screen.getByText('delegation_modal.actions.cannot_give_requested_header')
          .nextElementSibling,
      ).toHaveTextContent(/^sign$/);
      expect(
        screen.queryByText('delegation_modal.actions.cannot_give_header'),
      ).not.toBeInTheDocument();
      expect(lastSelection()).toEqual({ rightKeys: ['read', 'write'], isAdjusted: false });
    });

    it('does not warn when the right that cannot be given is not asked for', async () => {
      await renderApprove(['read'], true, ['sign']);

      expect(screen.queryByText(warning)).not.toBeInTheDocument();
      expect(screen.getByText('delegation_modal.actions.cannot_give_header')).toBeInTheDocument();
      expect(
        screen.queryByText('delegation_modal.actions.cannot_give_requested_header'),
      ).not.toBeInTheDocument();
      expect(lastSelection()).toEqual({ rightKeys: ['read'], isAdjusted: false });
    });

    it('shows only the warning when the approver cannot choose', () => {
      delegationCheck = rightsMeta.map((right) => ({
        right,
        result: right.key !== 'sign',
        reasonCodes: ['MissingRoleAccess'],
      }));
      render(
        <ResourceInfo
          resource={resource}
          toPartyName='Kari Nordmann'
          availableActions={[DelegationAction.APPROVE]}
          requestedRightKeys={['read', 'sign']}
        />,
      );

      expect(screen.queryByText(warning)).not.toBeInTheDocument();
      expect(screen.getByText('resource alert')).toBeInTheDocument();
      expect(screen.queryByRole('checkbox')).not.toBeInTheDocument();
    });
  });

  describe('when the one who asks already has some of the rights', () => {
    beforeEach(() => giveAccessTo('read'));

    it('checks and locks the given rights, and leaves them out of what is chosen', async () => {
      await renderApprove(['write']);

      expect(screen.getByRole('checkbox', { name: 'read' })).toBeChecked();
      expect(screen.getByRole('checkbox', { name: 'write' })).toBeChecked();
      expect(screen.getByRole('checkbox', { name: 'sign' })).not.toBeChecked();
      expect(lastSelection()).toEqual({ rightKeys: ['write'], isAdjusted: false });

      await toggle('read');

      expect(
        screen.getByText(
          'single_rights.action_popover.right_already_given_to {"user_name":"Kari Nordmann"}',
        ),
      ).toBeInTheDocument();
      expect(lastSelection()).toEqual({ rightKeys: ['write'], isAdjusted: false });
    });

    it('does not count the given rights as asked for when the whole service is asked for', async () => {
      await renderApprove(null);

      expect(lastSelection()).toEqual({ rightKeys: ['write', 'sign'], isAdjusted: false });

      await toggle('sign');

      expect(lastSelection()).toEqual({ rightKeys: ['write'], isAdjusted: true });
    });

    it('has nothing to choose and nothing adjusted when every right asked for is given', async () => {
      await renderApprove(['read']);

      expect(lastSelection()).toEqual({ rightKeys: [], isAdjusted: false });
    });

    // What the one who asks has does not help an approver who can give nothing
    it('still warns when the approver cannot give any of the rights', () => {
      delegationCheck = rightsMeta.map((right) => ({ right, result: false, reasonCodes: [] }));
      render(
        <ResourceInfo
          resource={resource}
          toPartyName='Kari Nordmann'
          availableActions={[DelegationAction.APPROVE]}
          requestedRightKeys={['write']}
          onApprovalSelectionChange={onSelectionChange}
        />,
      );

      expect(screen.getByText('resource alert')).toBeInTheDocument();
      expect(screen.queryByRole('checkbox')).not.toBeInTheDocument();
    });
  });

  it('checks every right and lets none be changed when the approver cannot choose', async () => {
    await renderApprove(['read'], false);

    screen.getAllByRole('checkbox').forEach((chip) => expect(chip).toBeChecked());
    expect(
      screen.getByText('delegation_modal.actions.approve_action_description'),
    ).toBeInTheDocument();
    expect(onSelectionChange).not.toHaveBeenCalled();
  });
});

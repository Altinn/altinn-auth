import { render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { PartyType } from '@/dataObjects/dtos/Party';

import type { UserSearchProps } from '../common/UserSearch/UserSearch';

import { ServiceUsersSection } from './ServiceUsersSection';

const delegateTrigger = vi.fn();
const revokeTrigger = vi.fn();
const canRedelegateResource = vi.fn();
const openSnackbar = vi.fn();

let delegations: unknown;
let rightHolders: unknown;
let delegableRights: {
  rights: { rightKey: string; delegable: boolean; delegationReasons: string[] }[];
  errorDetails: unknown;
};

// The list itself is covered by UserSearch's own tests; capture its props instead so the assertions
// stay on what this section decides: which users it hands over, and what each action does.
let userSearchProps: UserSearchProps;

// Pulled in transitively by the DelegationAction import chain (EditModal -> ResourceInfo ->
// LoadingAnimation). lottie-web needs a canvas, which jsdom does not implement.
vi.mock('lottie-react', () => ({ Lottie: () => null }));

vi.mock('../common/UserSearch/UserSearch', () => ({
  default: (props: UserSearchProps) => {
    userSearchProps = props;
    return <div data-testid='user-search'>{props.AddUserButton}</div>;
  },
}));

vi.mock('./ServiceUserModal', () => ({
  ServiceUserModal: ({
    user,
    availableActions,
    actionError,
  }: {
    user: { name: string };
    availableActions: string[];
    actionError?: { httpStatus: string } | null;
  }) => (
    <div data-testid='service-user-modal'>
      {`${user.name}:${availableActions.join(',')}`}
      {actionError && `:error ${actionError.httpStatus}`}
    </div>
  ),
}));

// Captured the same way as UserSearch's props: the dialog has its own tests, so what matters here
// is what this section does when it reports a user it has added.
let addUserProps: {
  resource?: { identifier: string };
  onUserAdded?: (user: { name: string; type: 'person' | 'org' }) => void;
};

vi.mock('./AddServiceUserModal', () => ({
  AddServiceUserButton: (props: {
    resource?: { identifier: string };
    onUserAdded?: (user: { name: string; type: 'person' | 'org' }) => void;
  }) => {
    addUserProps = props;
    return <button type='button'>{`add user for ${props.resource?.identifier}`}</button>;
  },
}));

vi.mock('../common/PartyRepresentationContext/PartyRepresentationContext', () => ({
  usePartyRepresentation: () => ({
    actingParty: { id: 'org' },
    fromParty: { id: 'org', name: 'Diskret Nær Tiger AS' },
  }),
}));

vi.mock('@/rtk/features/singleRights/singleRightsApi', () => ({
  useGetSingleRightsForRightholderQuery: () => delegations,
  useDelegateRightsMutation: () => [delegateTrigger, { isLoading: false }],
  useRevokeResourceMutation: () => [revokeTrigger, { isLoading: false }],
}));

vi.mock('@/rtk/features/connectionApi', () => ({
  useGetRightHoldersQuery: () => rightHolders,
}));

// The rights and the delegation check have their own tests; what this section decides from them is
// whether the service can be given to anyone at all.
vi.mock('../common/RightsPicker/useDelegableRights', () => ({
  useDelegableRights: () => ({ ...delegableRights, isLoading: false }),
}));

// Both have their own tests; what matters here is when the section shows them, and with what.
vi.mock('../common/DelegationModal/SingleRights/ResourceAlert', () => ({
  ResourceAlert: ({
    rightReasons,
    error,
  }: {
    rightReasons: string[];
    error?: { status: string } | null;
  }) => (
    <div data-testid='resource-alert'>
      {error ? `error ${error.status}` : rightReasons.join(',')}
    </div>
  ),
}));

vi.mock('../common/StatusSection/StatusSection', () => ({
  StatusSection: ({ cannotDelegateHere }: { cannotDelegateHere?: boolean }) =>
    cannotDelegateHere ? <div data-testid='cannot-delegate-here' /> : null,
}));

vi.mock('../common/ResourcePackages/ResourcePackages', () => ({ ResourcePackages: () => null }));

vi.mock('../common/RevokeConfirmation', () => ({
  // Runs the revoke straight away when redelegation is possible, mirroring useRevokeConfirmation.
  useRevokeConfirmation: () => ({
    confirmRevoke: async (_key: string, check: () => Promise<boolean>, revoke: () => void) => {
      if (await check()) revoke();
    },
    revokeConfirmationDialog: null,
  }),
  useCanRedelegateResource: () => ({ canRedelegateResource }),
}));

vi.mock('@altinn/altinn-components', async () => {
  const actual = await vi.importActual('@altinn/altinn-components');
  return { ...actual, useSnackbar: () => ({ openSnackbar }) };
});

const entity = (id: string, name: string) => ({ id, name, type: PartyType.Person });

const RESOURCE = { identifier: 'res-1', title: 'Skattemelding' } as never;

beforeEach(() => {
  vi.clearAllMocks();
  delegateTrigger.mockReturnValue({ unwrap: () => Promise.resolve() });
  revokeTrigger.mockReturnValue({ unwrap: () => Promise.resolve() });
  canRedelegateResource.mockResolvedValue(true);
  delegations = {
    data: [
      {
        resource: { identifier: 'res-1' },
        permissions: [{ to: entity('ola', 'Ola Nordmann'), from: entity('org', 'Tiger AS') }],
      },
      {
        resource: { identifier: 'res-2' },
        permissions: [{ to: entity('kari', 'Kari Nordmann'), from: entity('org', 'Tiger AS') }],
      },
    ],
    isLoading: false,
    isFetching: false,
    isError: false,
  };
  delegableRights = {
    rights: [
      { rightKey: 'read', delegable: true, delegationReasons: [] },
      { rightKey: 'write', delegable: false, delegationReasons: ['MissingRoleAccess'] },
    ],
    errorDetails: null,
  };
  rightHolders = {
    data: [{ party: { id: 'per', name: 'Per Person', type: 'Person' }, roles: [] }],
    isLoading: false,
    isFetching: false,
    isError: false,
  };
});

const renderSection = () =>
  render(
    <ServiceUsersSection
      resource={RESOURCE}
      isLoading={false}
    />,
  );

describe('ServiceUsersSection', () => {
  it('lists only the users holding a permission on this service', () => {
    renderSection();

    expect(userSearchProps.users?.map((user) => user.id)).toEqual(['ola']);
  });

  it('offers every right holder of the reportee as a delegation target', () => {
    renderSection();

    expect(userSearchProps.indirectUsers?.map((user) => user.id)).toEqual(['per']);
  });

  it('shows no users when the service has not been delegated to anyone', () => {
    delegations = { ...(delegations as object), data: [] };
    renderSection();

    expect(userSearchProps.users).toEqual([]);
  });

  const PER = { id: 'per', name: 'Per Person', type: PartyType.Person, isDeleted: false };

  const allDelegable = () => {
    delegableRights = {
      rights: [
        { rightKey: 'read', delegable: true, delegationReasons: [] },
        { rightKey: 'write', delegable: true, delegationReasons: [] },
      ],
      errorDetails: null,
    };
  };

  it('gives the whole service on the spot when every action can be passed on', async () => {
    allDelegable();
    renderSection();

    userSearchProps.onDelegate?.(PER);

    await vi.waitFor(() =>
      expect(delegateTrigger).toHaveBeenCalledWith({
        partyUuid: 'org',
        fromUuid: 'org',
        toUuid: 'per',
        resourceId: 'res-1',
        actionKeys: ['read', 'write'],
      }),
    );
    expect(screen.queryByTestId('service-user-modal')).not.toBeInTheDocument();
  });

  // As the resource list in the Users view does: the dialog shows which actions are left out.
  it('opens the dialog instead when only some of the actions can be passed on', async () => {
    renderSection();

    userSearchProps.onDelegate?.(PER);

    expect(await screen.findByTestId('service-user-modal')).toHaveTextContent(
      'Per Person:DELEGATE,REVOKE',
    );
    expect(delegateTrigger).not.toHaveBeenCalled();
  });

  it('opens the dialog on the user with the error when the delegation fails', async () => {
    allDelegable();
    delegateTrigger.mockReturnValue({
      unwrap: () => Promise.reject(Object.assign(new Error('boom'), { status: 500 })),
    });
    renderSection();

    userSearchProps.onDelegate?.(PER);

    expect(await screen.findByTestId('service-user-modal')).toHaveTextContent(
      'Per Person:DELEGATE,REVOKE:error 500',
    );
    expect(openSnackbar).not.toHaveBeenCalled();
  });

  it('opens the dialog without an earlier error when a user is selected afterwards', async () => {
    allDelegable();
    delegateTrigger.mockReturnValue({
      unwrap: () => Promise.reject(Object.assign(new Error('boom'), { status: 500 })),
    });
    renderSection();

    userSearchProps.onDelegate?.(PER);
    await screen.findByText(/error 500/);

    userSearchProps.onSelect?.({ ...PER, id: 'ola', name: 'Ola Nordmann' });

    expect(await screen.findByTestId('service-user-modal')).toHaveTextContent(
      'Ola Nordmann:DELEGATE,REVOKE',
    );
    expect(screen.getByTestId('service-user-modal')).not.toHaveTextContent('error');
  });

  // ResourceInfo hides the revoke button itself when the user does not hold the service.
  it('opens the dialog with both giving and revoking when a user is selected', async () => {
    renderSection();

    userSearchProps.onSelect?.({
      id: 'ola',
      name: 'Ola Nordmann',
      type: PartyType.Person,
      isDeleted: false,
    });

    expect(await screen.findByTestId('service-user-modal')).toHaveTextContent(
      'Ola Nordmann:DELEGATE,REVOKE',
    );
  });

  it('revokes the whole service from the user of the row that was acted on', async () => {
    renderSection();

    userSearchProps.onRevoke?.({
      id: 'ola',
      name: 'Ola Nordmann',
      type: PartyType.Person,
      isDeleted: false,
    });

    await vi.waitFor(() =>
      expect(revokeTrigger).toHaveBeenCalledWith({
        party: 'org',
        from: 'org',
        to: 'ola',
        resourceId: 'res-1',
      }),
    );
  });

  it('keeps the access when the revoke confirmation is not given', async () => {
    canRedelegateResource.mockResolvedValue(false);
    renderSection();

    userSearchProps.onRevoke?.({
      id: 'ola',
      name: 'Ola Nordmann',
      type: PartyType.Person,
      isDeleted: false,
    });

    await vi.waitFor(() => expect(canRedelegateResource).toHaveBeenCalledWith('res-1', 'ola'));
    expect(revokeTrigger).not.toHaveBeenCalled();
  });

  it('reports a failed revoke instead of leaving the row looking removed', async () => {
    revokeTrigger.mockReturnValue({ unwrap: () => Promise.reject(new Error('boom')) });
    renderSection();

    userSearchProps.onRevoke?.({
      id: 'ola',
      name: 'Ola Nordmann',
      type: PartyType.Person,
      isDeleted: false,
    });

    await vi.waitFor(() =>
      expect(openSnackbar).toHaveBeenCalledWith(expect.objectContaining({ color: 'danger' })),
    );
  });

  it('surfaces a technical error when the permissions cannot be loaded', async () => {
    delegations = {
      data: undefined,
      isLoading: false,
      isFetching: false,
      isError: true,
      error: { status: 500 },
    };
    renderSection();

    expect(await screen.findByRole('alert')).toBeInTheDocument();
  });

  it('offers adding a user for this service, which picks the actions in its own dialog', () => {
    renderSection();

    expect(screen.getByRole('button', { name: 'add user for res-1' })).toBeInTheDocument();
  });

  it('confirms an added user only once the refreshed list has arrived', async () => {
    const { rerender } = renderSection();
    const refetch = (isFetching: boolean) => {
      delegations = { ...(delegations as object), isFetching };
      rerender(
        <ServiceUsersSection
          resource={RESOURCE}
          isLoading={false}
        />,
      );
    };

    addUserProps.onUserAdded?.({ name: 'Medaljong', type: 'person' });

    // Still waiting for the delegations query, so the row the message is about does not exist yet.
    expect(openSnackbar).not.toHaveBeenCalled();

    refetch(true);
    refetch(false);

    await vi.waitFor(() =>
      expect(openSnackbar).toHaveBeenCalledWith(expect.objectContaining({ color: 'success' })),
    );
  });

  it('offers giving the service when the reportee may pass on at least one action', () => {
    renderSection();

    expect(userSearchProps.canDelegate).toBe(true);
    expect(screen.queryByTestId('resource-alert')).not.toBeInTheDocument();
  });

  // UserSearch hides the add button, the inline delegate and the users without access when told the
  // service cannot be given, so the section only has to say why.
  it('explains why and hides the ways of giving it when no action can be passed on', () => {
    delegableRights = {
      rights: [
        { rightKey: 'read', delegable: false, delegationReasons: ['MissingRoleAccess'] },
        { rightKey: 'write', delegable: false, delegationReasons: ['MissingRoleAccess'] },
      ],
      errorDetails: null,
    };
    renderSection();

    expect(userSearchProps.canDelegate).toBe(false);
    expect(screen.getByTestId('resource-alert')).toHaveTextContent(
      'MissingRoleAccess,MissingRoleAccess',
    );
  });

  // Both are shown, as ResourceInfo does in the dialogs.
  it('hides the ways of giving an undelegable service, and says so in both places', () => {
    render(
      <ServiceUsersSection
        resource={{ identifier: 'res-1', title: 'Skattemelding', delegable: false } as never}
        isLoading={false}
      />,
    );

    expect(userSearchProps.canDelegate).toBe(false);
    expect(screen.getByTestId('cannot-delegate-here')).toBeInTheDocument();
    expect(screen.getByTestId('resource-alert')).toBeInTheDocument();
  });

  // The alert makes the failure visible on the page, so hiding the button does not disguise it as
  // missing rights, and the dialog would only have shown the same error.
  it('reports a failed check on the page instead of offering the service', () => {
    delegableRights = { rights: [], errorDetails: { status: '500', time: 'now' } };
    renderSection();

    expect(userSearchProps.canDelegate).toBe(false);
    expect(screen.getByTestId('resource-alert')).toHaveTextContent('error 500');
  });
});

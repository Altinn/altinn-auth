import React from 'react';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { PartyType, type PartyEntity } from '@/dataObjects/dtos/Party';

import { DeleteSystemUserModal } from './DeleteSystemUserModal';

const deleteFromUsers = vi.fn();
const deleteFromClientAdministration = vi.fn();
const idleState = { isLoading: false, isError: false, error: undefined };

const organization: PartyEntity = {
  id: 'org-uuid',
  name: 'DISKRET NÆR TIGER AS',
  type: PartyType.Organization,
  isDeleted: false,
};
const systemUser: PartyEntity = {
  id: 'system-user-uuid',
  name: 'Regnskapssystem',
  type: PartyType.SystemUser,
  isDeleted: false,
};

vi.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
  Trans: ({ i18nKey }: { i18nKey: string }) => <p>{i18nKey}</p>,
}));

vi.mock('@/rtk/features/connectionApi', () => ({
  useDeleteSystemUserFromUsersMutation: () => [deleteFromUsers, idleState],
}));

vi.mock('@/rtk/features/clientApi', () => ({
  useDeleteSystemUserFromClientAdministrationMutation: () => [
    deleteFromClientAdministration,
    idleState,
  ],
}));

vi.mock('../PartyRepresentationContext/PartyRepresentationContext', () => ({
  usePartyRepresentation: () => ({
    actingParty: organization,
    fromParty: organization,
    toParty: systemUser,
  }),
}));

vi.mock('../LoadingAnimation/LoadingAnimation', () => ({
  LoadingAnimation: ({ onAnimationEnd }: { onAnimationEnd?: () => void }) => (
    <button onClick={onAnimationEnd}>animation-done</button>
  ),
}));

const succeed = (mutation: ReturnType<typeof vi.fn>) =>
  mutation.mockReturnValue({ unwrap: vi.fn().mockResolvedValue(undefined) });

beforeEach(() => {
  vi.clearAllMocks();
});

describe('DeleteSystemUserModal', () => {
  it('deletes through the users endpoint from the users page', async () => {
    succeed(deleteFromUsers);
    const onDeleted = vi.fn();
    render(
      <DeleteSystemUserModal
        area='users'
        onClose={vi.fn()}
        onDeleted={onDeleted}
      />,
    );

    await userEvent.click(screen.getByRole('button', { name: 'delete_system_user.yes_button' }));

    expect(deleteFromUsers).toHaveBeenCalledWith({
      party: organization.id,
      systemUser: systemUser.id,
    });
    expect(deleteFromClientAdministration).not.toHaveBeenCalled();

    await userEvent.click(screen.getByRole('button', { name: 'animation-done' }));
    expect(onDeleted).toHaveBeenCalled();
  });

  it('deletes through the client administration endpoint from client administration', async () => {
    succeed(deleteFromClientAdministration);
    render(
      <DeleteSystemUserModal
        area='clientAdministration'
        onClose={vi.fn()}
        onDeleted={vi.fn()}
      />,
    );

    await userEvent.click(screen.getByRole('button', { name: 'delete_system_user.yes_button' }));

    expect(deleteFromClientAdministration).toHaveBeenCalledWith({
      party: organization.id,
      systemUser: systemUser.id,
    });
    expect(deleteFromUsers).not.toHaveBeenCalled();
  });

  it('stays open and does not report success when the deletion fails', async () => {
    deleteFromUsers.mockReturnValue({ unwrap: vi.fn().mockRejectedValue({ status: 500 }) });
    const onDeleted = vi.fn();
    render(
      <DeleteSystemUserModal
        area='users'
        onClose={vi.fn()}
        onDeleted={onDeleted}
      />,
    );

    await userEvent.click(screen.getByRole('button', { name: 'delete_system_user.yes_button' }));

    expect(screen.getByRole('button', { name: 'delete_system_user.yes_button' })).toBeVisible();
    expect(screen.queryByRole('button', { name: 'animation-done' })).not.toBeInTheDocument();
    expect(onDeleted).not.toHaveBeenCalled();
  });

  it('closes without deleting on cancel', async () => {
    const onClose = vi.fn();
    render(
      <DeleteSystemUserModal
        area='users'
        onClose={onClose}
        onDeleted={vi.fn()}
      />,
    );

    await userEvent.click(screen.getByRole('button', { name: 'common.cancel' }));

    expect(onClose).toHaveBeenCalled();
    expect(deleteFromUsers).not.toHaveBeenCalled();
  });
});

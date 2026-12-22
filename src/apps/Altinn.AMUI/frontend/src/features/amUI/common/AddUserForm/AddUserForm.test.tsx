import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { PartyType } from '@/dataObjects/dtos/Party';

import { AddUserForm } from './AddUserForm';

const onSubmit = vi.fn();
const onKindChange = vi.fn();

let organization: unknown;
let availableSystemUsers: unknown;
const useAvailableSystemUsers = vi.fn();

vi.mock('lottie-react', () => ({ Lottie: () => null }));

vi.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
  Trans: ({ i18nKey }: { i18nKey: string }) => i18nKey,
}));

vi.mock('@/rtk/features/lookupApi', () => ({
  useGetOrganizationQuery: () => organization,
}));

vi.mock('../RecipientFields/useAvailableSystemUsers', () => ({
  useAvailableSystemUsers: (...args: unknown[]) => {
    useAvailableSystemUsers(...args);
    return availableSystemUsers;
  },
}));

const form = (isSubmitting = false) => (
  <AddUserForm
    heading='add_user_heading'
    headingId='add-user-heading'
    recipientKinds={[
      { type: PartyType.Person, submitLabel: 'add_person' },
      { type: PartyType.Organization, submitLabel: 'add_org' },
      { type: PartyType.SystemUser, addAs: 'rightHolder', submitLabel: 'add_system_user' },
    ]}
    onKindChange={onKindChange}
    isSubmitting={isSubmitting}
    onSubmit={onSubmit}
  />
);

const renderForm = () => render(form());

const fillPerson = async () => {
  await userEvent.type(screen.getByLabelText('new_user_modal.person_identifier'), '20838198385');
  await userEvent.type(screen.getByLabelText('common.last_name'), 'Medaljong');
};

const submitPerson = () => userEvent.click(screen.getByRole('button', { name: 'add_person' }));

beforeEach(() => {
  vi.clearAllMocks();
  organization = { data: undefined, isFetching: false, isError: false };
  availableSystemUsers = {
    systemUsers: [
      { id: 'su-1', name: 'Regnskap integrasjon', systemName: 'Regnskapssystem' },
      { id: 'su-2', name: 'Lønn integrasjon', systemName: 'Lønnssystem' },
    ],
    isLoading: false,
    isError: false,
    error: undefined,
  };
});

describe('AddUserForm', () => {
  // The flow's dialog names itself by this id, so it has to land on the heading.
  it('renders the heading under the id the dialog is labelled by', () => {
    renderForm();

    expect(screen.getByRole('heading', { level: 2, name: 'add_user_heading' })).toHaveAttribute(
      'id',
      'add-user-heading',
    );
  });

  it('hands the flow the person as typed', async () => {
    renderForm();
    await fillPerson();
    await submitPerson();

    expect(onSubmit).toHaveBeenCalledWith({
      kind: PartyType.Person,
      personIdentifier: '20838198385',
      lastName: 'Medaljong',
    });
  });

  it('hands the flow the organisation its lookup found', async () => {
    organization = {
      data: {
        id: 'org-uuid',
        name: 'Diskret Nær Tiger AS',
        type: 'Organization',
        organizationIdentifier: '310202398',
        isDeleted: false,
      },
      isFetching: false,
      isError: false,
    };
    renderForm();
    await userEvent.click(screen.getByRole('tab', { name: 'new_user_modal.organization' }));
    await userEvent.type(screen.getByLabelText('common.org_number'), '310202398');
    await userEvent.click(screen.getByRole('button', { name: 'add_org' }));

    expect(onSubmit.mock.calls[0][0]).toMatchObject({
      kind: PartyType.Organization,
      organization: { id: 'org-uuid' },
    });
  });

  // So the flow can clear an error about the recipient on the tab that was left.
  it('reports a change of tab', async () => {
    renderForm();
    await userEvent.click(screen.getByRole('tab', { name: 'new_user_modal.organization' }));

    expect(onKindChange).toHaveBeenCalledWith(PartyType.Organization);
  });

  // The flow decides when it is working; the form only has to respect that.
  it('cannot be submitted, nor edited, while the flow says it is submitting', async () => {
    const { rerender } = renderForm();
    await fillPerson();
    rerender(form(true));

    expect(screen.getByRole('button', { name: 'add_person' })).toBeDisabled();
    expect(screen.getByLabelText('common.last_name')).toBeDisabled();
    await submitPerson();
    expect(onSubmit).not.toHaveBeenCalled();
  });

  // The flow says which system users the tab lists; the form passes that on to the lookup.
  it('looks up the system users of the type the flow asks for', async () => {
    renderForm();
    await userEvent.click(screen.getByRole('tab', { name: 'new_user_modal.system_user' }));

    expect(useAvailableSystemUsers).toHaveBeenCalledWith('rightHolder');
  });

  it('hands the flow the system user picked', async () => {
    renderForm();
    await userEvent.click(screen.getByRole('tab', { name: 'new_user_modal.system_user' }));
    const submitButton = screen.getByRole('button', { name: 'add_system_user' });
    expect(submitButton).toBeDisabled();

    await userEvent.click(screen.getByRole('radio', { name: /Lønn integrasjon/ }));
    await userEvent.click(submitButton);

    expect(onSubmit).toHaveBeenCalledWith({
      kind: PartyType.SystemUser,
      systemUser: { id: 'su-2', name: 'Lønn integrasjon' },
    });
  });

  it('says so when there is no system user left to add', async () => {
    availableSystemUsers = { systemUsers: [], isLoading: false, isError: false, error: undefined };
    renderForm();
    await userEvent.click(screen.getByRole('tab', { name: 'new_user_modal.system_user' }));

    expect(screen.getByText('new_user_modal.no_system_users')).toBeInTheDocument();
    expect(screen.queryByRole('radio')).not.toBeInTheDocument();
  });
});

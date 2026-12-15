import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { PartyType } from '@/dataObjects/dtos/Party';
import { getActionError, type ActionError } from '@/resources/hooks/useActionError';
import { useAddAdministratorMutation } from '@/rtk/features/bankruptcyEstateApi';

import { AddUserDialog } from '../common/AddUserForm/AddUserDialog';
import { AddUserForm } from '../common/AddUserForm/AddUserForm';
import type { Recipient } from '../common/AddUserForm/recipient';

import { AddAdministratorErrorAlert } from './AddAdministratorErrorAlert';

export const AddAdministratorButton = () => {
  const { t } = useTranslation();
  const [error, setError] = useState<ActionError | null>(null);
  const [addAdministrator, { isLoading: isSubmitting }] = useAddAdministratorMutation();

  const handleAddAdministrator = async (recipient: Recipient, close: () => void) => {
    if (recipient.kind !== PartyType.Person) {
      return;
    }
    setError(null);
    try {
      await addAdministrator({
        personIdentifier: recipient.personIdentifier,
        lastName: recipient.lastName,
      }).unwrap();
    } catch (e: unknown) {
      setError(getActionError(e));
      return;
    }
    close();
  };

  return (
    <AddUserDialog
      triggerLabel={t('bankruptcy_estate_administration_page.add_administrator_button')}
      triggerProps={{ 'data-color': 'company', 'data-size': 'sm' }}
      onClose={() => setError(null)}
    >
      {({ headingId, close }) => (
        <AddUserForm
          heading={t('bankruptcy_estate_administration_page.add_administrator_heading')}
          headingId={headingId}
          description={t('bankruptcy_estate_administration_page.add_administrator_description')}
          recipientKinds={[{ type: PartyType.Person, submitLabel: t('common.give_poa') }]}
          isSubmitting={isSubmitting}
          onSubmit={(recipient) => void handleAddAdministrator(recipient, close)}
        >
          <AddAdministratorErrorAlert error={error} />
        </AddUserForm>
      )}
    </AddUserDialog>
  );
};

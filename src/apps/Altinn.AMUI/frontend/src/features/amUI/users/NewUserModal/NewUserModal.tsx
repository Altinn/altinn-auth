import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { getActionError } from '@/resources/hooks/useActionError';
import { PartyType, type PartyEntity } from '@/dataObjects/dtos/Party';
import { useAddRightHolderMutation } from '@/rtk/features/connectionApi';

import { AddUserDialog } from '../../common/AddUserForm/AddUserDialog';
import { AddUserForm } from '../../common/AddUserForm/AddUserForm';
import { toAddRightHolderArgs, type Recipient } from '../../common/AddUserForm/recipient';
import { SubmitErrorAlert, type SubmitError } from '../../common/AddUserForm/SubmitErrorAlert';

/**
 * NewUserButton component renders a button that, when clicked, opens a modal to add a new user.
 * @component
 */
interface NewUserButtonProps {
  variant: 'primary' | 'secondary';
  onComplete?: (user: PartyEntity) => void;
}

export const NewUserButton: React.FC<NewUserButtonProps> = ({ variant, onComplete }) => {
  const { t } = useTranslation();
  const [submitError, setSubmitError] = useState<SubmitError | null>(null);
  const [addRightHolder, { isLoading: isSubmitting }] = useAddRightHolderMutation();

  const handleSubmit = async (recipient: Recipient, close: () => void) => {
    setSubmitError(null);
    let toUuid: string;
    try {
      toUuid = await addRightHolder(toAddRightHolderArgs(recipient)).unwrap();
    } catch (error: unknown) {
      setSubmitError({ error: getActionError(error), recipientKind: recipient.kind });
      return;
    }
    close();
    onComplete?.(
      recipient.kind === 'person'
        ? { id: toUuid, name: recipient.lastName, type: PartyType.Person, isDeleted: false }
        : {
            id: recipient.organization.id,
            name: recipient.organization.name,
            type: PartyType.Organization,
            isDeleted: false,
            organizationIdentifier: recipient.organization.organizationIdentifier,
          },
    );
  };

  return (
    <AddUserDialog
      triggerLabel={t('new_user_modal.trigger_button')}
      triggerVariant={variant}
      onClose={() => setSubmitError(null)}
    >
      {({ headingId, close }) => (
        <AddUserForm
          heading={t('new_user_modal.modal_title')}
          headingId={headingId}
          recipientKinds={[
            { type: 'person', submitLabel: t('new_user_modal.add_person_button') },
            { type: 'org', submitLabel: t('new_user_modal.add_org_button') },
          ]}
          onKindChange={() => setSubmitError(null)}
          isSubmitting={isSubmitting}
          onSubmit={(recipient) => void handleSubmit(recipient, close)}
        >
          <SubmitErrorAlert submitError={submitError} />
        </AddUserForm>
      )}
    </AddUserDialog>
  );
};

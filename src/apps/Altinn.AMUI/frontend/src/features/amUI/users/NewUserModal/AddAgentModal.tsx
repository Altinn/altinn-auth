import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { getActionError } from '@/resources/hooks/useActionError';
import { useAddAgentMutation, type AssignmentDto } from '@/rtk/features/clientApi';
import { PartyType, type PartyEntity } from '@/dataObjects/dtos/Party';

import { AddUserDialog } from '../../common/AddUserForm/AddUserDialog';
import { AddUserForm } from '../../common/AddUserForm/AddUserForm';
import type { Recipient } from '../../common/AddUserForm/recipient';
import { SubmitErrorAlert, type SubmitError } from '../../common/AddUserForm/SubmitErrorAlert';

interface AddAgentButtonProps {
  variant: 'primary' | 'secondary';
  onComplete?: (user: PartyEntity) => void;
}

export const AddAgentButton: React.FC<AddAgentButtonProps> = ({ variant, onComplete }) => {
  const { t } = useTranslation();
  const [submitError, setSubmitError] = useState<SubmitError | null>(null);
  const [addAgent, { isLoading: isSubmitting }] = useAddAgentMutation();

  const handleAddAgent = async (recipient: Recipient, close: () => void) => {
    if (recipient.kind !== 'person') {
      return;
    }
    setSubmitError(null);
    let assignment: AssignmentDto;
    try {
      assignment = await addAgent({
        personInput: {
          personIdentifier: recipient.personIdentifier,
          lastName: recipient.lastName,
        },
      }).unwrap();
    } catch (error: unknown) {
      setSubmitError({ error: getActionError(error), recipientKind: 'person' });
      return;
    }
    close();
    onComplete?.({
      id: assignment.toId || assignment.id,
      name: recipient.lastName,
      type: PartyType.Person,
      isDeleted: false,
    });
  };

  return (
    <AddUserDialog
      triggerLabel={t('client_administration_page.add_agent_button')}
      triggerVariant={variant}
      onClose={() => setSubmitError(null)}
    >
      {({ headingId, close }) => (
        <AddUserForm
          heading={t('client_administration_page.add_agent_button')}
          headingId={headingId}
          recipientKinds={[{ type: 'person', submitLabel: t('new_user_modal.add_person_button') }]}
          isSubmitting={isSubmitting}
          onSubmit={(recipient) => void handleAddAgent(recipient, close)}
        >
          <SubmitErrorAlert submitError={submitError} />
        </AddUserForm>
      )}
    </AddUserDialog>
  );
};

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
    if (recipient.kind === PartyType.Organization) {
      return;
    }
    setSubmitError(null);
    let assignment: AssignmentDto;
    try {
      assignment = await addAgent(
        recipient.kind === PartyType.Person
          ? {
              personInput: {
                personIdentifier: recipient.personIdentifier,
                lastName: recipient.lastName,
              },
            }
          : { to: recipient.systemUser.id },
      ).unwrap();
    } catch (error: unknown) {
      setSubmitError({ error: getActionError(error), recipientKind: recipient.kind });
      return;
    }
    close();
    onComplete?.(
      recipient.kind === PartyType.Person
        ? {
            id: assignment.toId || assignment.id,
            name: recipient.lastName,
            type: PartyType.Person,
            isDeleted: false,
          }
        : {
            id: recipient.systemUser.id,
            name: recipient.systemUser.name,
            type: PartyType.SystemUser,
            isDeleted: false,
          },
    );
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
          recipientKinds={[
            { type: PartyType.Person, submitLabel: t('new_user_modal.add_person_button') },
            // Standard system users are not agents to begin with; agent ones always are.
            ...(window.featureFlags?.showSystemUsersAsRightHolders
              ? [
                  {
                    type: PartyType.SystemUser as const,
                    systemUserType: 'standard' as const,
                    submitLabel: t('new_user_modal.add_system_user_button'),
                  },
                ]
              : []),
          ]}
          onKindChange={() => setSubmitError(null)}
          isSubmitting={isSubmitting}
          onSubmit={(recipient) => void handleAddAgent(recipient, close)}
        >
          <SubmitErrorAlert submitError={submitError} />
        </AddUserForm>
      )}
    </AddUserDialog>
  );
};

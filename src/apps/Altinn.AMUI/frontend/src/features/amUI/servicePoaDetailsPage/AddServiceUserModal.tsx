import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { getActionError } from '@/resources/hooks/useActionError';
import { useAddRightHolderMutation } from '@/rtk/features/connectionApi';
import {
  useDelegateRightsMutation,
  type ServiceResource,
} from '@/rtk/features/singleRights/singleRightsApi';

import { usePartyRepresentation } from '../common/PartyRepresentationContext/PartyRepresentationContext';
import { AddUserDialog, type AddUserDialogApi } from '../common/AddUserForm/AddUserDialog';
import { AddUserForm } from '../common/AddUserForm/AddUserForm';
import { toAddRightHolderArgs, type Recipient } from '../common/AddUserForm/recipient';
import { SubmitErrorAlert, type SubmitError } from '../common/AddUserForm/SubmitErrorAlert';
import { RightsPicker } from '../common/RightsPicker/RightsPicker';
import { useDelegableRights } from '../common/RightsPicker/useDelegableRights';

/** The user as the dialog knows them: a person is only known by the last name that was typed. */
export interface AddedServiceUser {
  name: string;
  type: 'person' | 'org';
}

interface AddServiceUserButtonProps {
  /*** The service being given */
  resource?: ServiceResource;
  /*** Called once the user both exists and holds the service */
  onUserAdded: (user: AddedServiceUser) => void;
}

/**
 * Adds a person or an organisation as a right holder and gives them the service in one step.
 *
 * The single rights API delegates to a party uuid, which a brand-new right holder does not have
 * yet, so submitting creates the right holder first and delegates with the uuid that comes back.
 * The actions are picked alongside the recipient because neither the rights meta nor the delegation
 * check depends on who the recipient is.
 */
export const AddServiceUserButton = ({ resource, onUserAdded }: AddServiceUserButtonProps) => {
  const { t } = useTranslation();

  return (
    <AddUserDialog triggerLabel={t('new_user_modal.trigger_button')}>
      {(dialog) => (
        <AddServiceUserForm
          {...dialog}
          resourceId={resource?.identifier ?? ''}
          onUserAdded={onUserAdded}
        />
      )}
    </AddUserDialog>
  );
};

interface AddServiceUserFormProps extends AddUserDialogApi {
  resourceId: string;
  onUserAdded: (user: AddedServiceUser) => void;
}

// Mounted only while the dialog is open, so the picked rights and any error start fresh each time.
const AddServiceUserForm = ({
  headingId,
  close,
  resourceId,
  onUserAdded,
}: AddServiceUserFormProps) => {
  const { t } = useTranslation();
  const { actingParty, fromParty } = usePartyRepresentation();
  const [submitError, setSubmitError] = useState<SubmitError | null>(null);
  // Held across both requests: between them neither mutation reports itself as loading.
  const [isSubmitting, setIsSubmitting] = useState(false);

  const [addRightHolder] = useAddRightHolderMutation();
  const [delegateRights] = useDelegateRightsMutation();

  // The page hides this button when the service cannot be given to anyone, and says why there.
  const { rights, setRights, isLoading, errorDetails } = useDelegableRights({ resourceId });

  const actionKeys = rights.filter((r) => r.checked).map((r) => r.rightKey);

  const handleSubmit = async (recipient: Recipient) => {
    setSubmitError(null);
    setIsSubmitting(true);
    try {
      let toUuid: string;
      try {
        toUuid = await addRightHolder(toAddRightHolderArgs(recipient)).unwrap();
      } catch (error: unknown) {
        setSubmitError({ error: getActionError(error), recipientKind: recipient.kind });
        return;
      }
      try {
        await delegateRights({
          partyUuid: actingParty?.id ?? '',
          fromUuid: fromParty?.id ?? '',
          toUuid,
          resourceId,
          actionKeys,
        }).unwrap();
      } catch (error: unknown) {
        // The right holder exists by now, so nothing here can mean "no such person".
        setSubmitError({ error: getActionError(error) });
        return;
      }

      // Closed first: a snackbar raised over an open dialog is not announced, because screen readers
      // scope the live region to the dialog. A brand-new person has no name until the list reloads,
      // so the last name that was typed is what is reported, as the other add-user flows do.
      close();
      onUserAdded({
        name: recipient.kind === 'person' ? recipient.lastName : recipient.organization.name,
        type: recipient.kind,
      });
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <AddUserForm
      heading={t('service_poa_details_page.add_user_modal.heading')}
      headingId={headingId}
      recipientKinds={[
        { type: 'person', submitLabel: t('common.give_poa') },
        { type: 'org', submitLabel: t('common.give_poa') },
      ]}
      isSubmitDisabled={
        !actingParty?.id || !fromParty?.id || actionKeys.length === 0 || isLoading || !!errorDetails
      }
      onKindChange={() => setSubmitError(null)}
      isSubmitting={isSubmitting}
      onSubmit={(recipient) => void handleSubmit(recipient)}
    >
      <RightsPicker
        heading={t('service_poa_details_page.add_user_modal.user_will_receive')}
        rights={rights}
        setRights={setRights}
        accessToAllLabel={t('delegation_modal.actions.access_to_all')}
        actionDescription={t('delegation_modal.actions.action_description')}
        isLoading={isLoading}
        errorDetails={errorDetails}
        errorContext={`resource: ${resourceId}`}
      />
      <SubmitErrorAlert submitError={submitError} />
    </AddUserForm>
  );
};

import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useDispatch } from 'react-redux';

import { PartyType } from '@/dataObjects/dtos/Party';
import { getActionError } from '@/resources/hooks/useActionError';
import { connectionApi } from '@/rtk/features/connectionApi';
import { useDelegateInstanceRightsMutation } from '@/rtk/features/instanceApi';

import { usePartyRepresentation } from '../common/PartyRepresentationContext/PartyRepresentationContext';
import { AddUserDialog, type AddUserDialogApi } from '../common/AddUserForm/AddUserDialog';
import { AddUserForm } from '../common/AddUserForm/AddUserForm';
import type { Recipient } from '../common/AddUserForm/recipient';
import { SubmitErrorAlert, type SubmitError } from '../common/AddUserForm/SubmitErrorAlert';
import { RightsPicker } from '../common/RightsPicker/RightsPicker';
import { useDelegableRights } from '../common/RightsPicker/useDelegableRights';

interface AddUserButtonProps {
  resourceId: string;
  instanceUrn: string;
}

export const AddUserButton = ({ resourceId, instanceUrn }: AddUserButtonProps) => {
  const { t } = useTranslation();
  const { actingParty } = usePartyRepresentation();
  const dispatch = useDispatch();
  const [delegateInstanceRights, { isLoading: isSubmitting }] = useDelegateInstanceRightsMutation();

  const delegate = async (
    person: { personIdentifier: string; lastName: string },
    directRightKeys: string[],
  ) => {
    await delegateInstanceRights({
      party: actingParty?.id || '',
      resource: resourceId,
      instance: instanceUrn,
      input: { to: person, directRightKeys },
    }).unwrap();
    dispatch(connectionApi.util.invalidateTags(['Connections']));
  };

  return (
    <AddUserDialog triggerLabel={t('new_user_modal.trigger_button')}>
      {(dialog) => (
        <AddInstanceUserForm
          {...dialog}
          resourceId={resourceId}
          instanceUrn={instanceUrn}
          isSubmitting={isSubmitting}
          delegate={delegate}
        />
      )}
    </AddUserDialog>
  );
};

interface AddInstanceUserFormProps extends AddUserDialogApi {
  resourceId: string;
  instanceUrn: string;
  isSubmitting: boolean;
  /** Delegates the rights; rejects if the request fails */
  delegate: (
    person: { personIdentifier: string; lastName: string },
    directRightKeys: string[],
  ) => Promise<void>;
}

// Mounted only while the dialog is open, so the recipient, picked rights and any error start
// fresh each time, and a request that fails after the dialog was dismissed shows no error.
const AddInstanceUserForm = ({
  headingId,
  close,
  resourceId,
  instanceUrn,
  isSubmitting,
  delegate,
}: AddInstanceUserFormProps) => {
  const { t } = useTranslation();
  const { actingParty } = usePartyRepresentation();
  const [submitError, setSubmitError] = useState<SubmitError | null>(null);

  const { rights, setRights, isLoading, errorDetails } = useDelegableRights({
    resourceId,
    instanceUrn,
  });

  const directRightKeys = rights.filter((r) => r.checked).map((r) => r.rightKey);

  const handleSubmit = async (recipient: Recipient) => {
    if (recipient.kind !== PartyType.Person) {
      return;
    }
    setSubmitError(null);
    try {
      await delegate(
        { personIdentifier: recipient.personIdentifier, lastName: recipient.lastName },
        directRightKeys,
      );
    } catch (error: unknown) {
      setSubmitError({ error: getActionError(error), recipientKind: PartyType.Person });
      return;
    }
    close();
  };

  return (
    <AddUserForm
      heading={t('instance_detail_page.add_user_modal.heading')}
      headingId={headingId}
      recipientKinds={[{ type: PartyType.Person, submitLabel: t('common.give_poa') }]}
      isSubmitDisabled={
        !actingParty?.id || directRightKeys.length === 0 || isLoading || !!errorDetails
      }
      isSubmitting={isSubmitting}
      onSubmit={(recipient) => void handleSubmit(recipient)}
    >
      <RightsPicker
        heading={t('instance_detail_page.add_user_modal.user_will_receive')}
        rights={rights}
        setRights={setRights}
        accessToAllLabel={t('delegation_modal.instance_actions.access_to_all')}
        actionDescription={t('delegation_modal.instance_actions.action_description')}
        isLoading={isLoading}
        errorDetails={errorDetails}
        errorContext={`resource: ${resourceId} - instance: ${instanceUrn}`}
      />
      <SubmitErrorAlert submitError={submitError} />
    </AddUserForm>
  );
};

import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { getActionError, type ActionError } from '@/resources/hooks/useActionError';
import { useAddRightHolderMutation } from '@/rtk/features/connectionApi';
import { useDelegatePackageMutation, type AccessPackage } from '@/rtk/features/accessPackageApi';
import { PartyType, type PartyEntity } from '@/dataObjects/dtos/Party';

import { usePartyRepresentation } from '../common/PartyRepresentationContext/PartyRepresentationContext';
import { AddUserDialog } from '../common/AddUserForm/AddUserDialog';
import { AddUserForm } from '../common/AddUserForm/AddUserForm';
import {
  recipientName,
  toAddRightHolderArgs,
  type Recipient,
  type RecipientKind,
} from '../common/AddUserForm/recipient';
import { SubmitErrorAlert, type SubmitError } from '../common/AddUserForm/SubmitErrorAlert';
import { usePackageWarningDialog } from '../common/PackageWarningDialog';

import { DelegateErrorAlert } from './DelegateErrorAlert';

/** The user as the dialog knows them: a person is only known by the last name that was typed. */
export interface AddedPackageUser {
  name: string;
  type: RecipientKind;
}

interface AddPackageUserButtonProps {
  accessPackage?: AccessPackage;
  /*** Called once the user both exists and holds the package */
  onUserAdded: (user: AddedPackageUser) => void;
}

/** A failed delegation, reported the same way as one to an existing user on the page. */
interface DelegateError {
  error: ActionError;
  targetParty: PartyEntity;
}

/**
 * The package warning and the delegation error need to know whether the recipient is a person or an
 * organisation, before they exist as a right holder, so they are given a party that holds only that
 * and the name.
 */
const toRecipientParty = (recipient: Recipient): PartyEntity => ({
  partyId: 0,
  id: recipient.kind === PartyType.Organization ? recipient.organization.id : '',
  name: recipientName(recipient),
  type: recipient.kind,
  isDeleted: false,
});

/**
 * Adds a person or an organisation as a right holder and gives them the access package in one step.
 *
 * The package is delegated to a party uuid, which a brand-new right holder does not have yet, so
 * submitting creates the right holder first and delegates with the uuid that comes back. Packages
 * that need a warning are confirmed before either request, so a cancel leaves nothing half done.
 */
export const AddPackageUserButton = ({ accessPackage, onUserAdded }: AddPackageUserButtonProps) => {
  const { t } = useTranslation();
  const { actingParty, fromParty } = usePartyRepresentation();
  const [submitError, setSubmitError] = useState<SubmitError | null>(null);
  const [delegateError, setDelegateError] = useState<DelegateError | null>(null);
  // Held across both requests: between them neither mutation reports itself as loading.
  const [isSubmitting, setIsSubmitting] = useState(false);

  const [addRightHolder] = useAddRightHolderMutation();
  const [delegatePackage] = useDelegatePackageMutation();
  const { confirmPackageAction, packageWarningDialog } = usePackageWarningDialog();

  const clearErrors = () => {
    setSubmitError(null);
    setDelegateError(null);
  };

  const addAndDelegate = async (recipient: Recipient, close: () => void) => {
    if (!accessPackage || !actingParty || !fromParty) return;
    clearErrors();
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
        await delegatePackage({
          to: toUuid,
          packageId: accessPackage.id,
          from: fromParty.id,
          party: actingParty.id,
        }).unwrap();
      } catch (error: unknown) {
        // The right holder exists by now, so nothing here can mean "no such person".
        setDelegateError({
          error: getActionError(error),
          targetParty: toRecipientParty(recipient),
        });
        return;
      }

      // Closed first: a snackbar raised over an open dialog is not announced, because screen readers
      // scope the live region to the dialog. A brand-new person has no name until the list reloads,
      // so the last name that was typed is what is reported, as the other add-user flows do.
      close();
      onUserAdded({ name: recipientName(recipient), type: recipient.kind });
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleSubmit = (recipient: Recipient, close: () => void) => {
    if (!accessPackage || !fromParty) return;
    confirmPackageAction(
      { action: 'delegate', accessPackage, fromParty, toParty: toRecipientParty(recipient) },
      () => void addAndDelegate(recipient, close),
    );
  };

  return (
    <>
      <AddUserDialog
        triggerLabel={t('new_user_modal.trigger_button')}
        onClose={clearErrors}
      >
        {({ headingId, close }) => (
          <AddUserForm
            heading={t('package_poa_details_page.add_user_modal.heading')}
            headingId={headingId}
            recipientKinds={[
              { type: PartyType.Person, submitLabel: t('common.give_poa') },
              { type: PartyType.Organization, submitLabel: t('common.give_poa') },
              ...(window.featureFlags?.showSystemUsersAsRightHolders
                ? [
                    {
                      type: PartyType.SystemUser as const,
                      systemUserType: 'standard' as const,
                      submitLabel: t('common.give_poa'),
                    },
                  ]
                : []),
            ]}
            isSubmitDisabled={!accessPackage || !actingParty?.id || !fromParty?.id}
            onKindChange={clearErrors}
            isSubmitting={isSubmitting}
            onSubmit={(recipient) => handleSubmit(recipient, close)}
          >
            <div aria-live='assertive'>
              {delegateError && (
                <DelegateErrorAlert
                  error={delegateError.error}
                  targetParty={delegateError.targetParty}
                  headingLevel={3}
                />
              )}
            </div>
            <SubmitErrorAlert submitError={submitError} />
          </AddUserForm>
        )}
      </AddUserDialog>
      {packageWarningDialog}
    </>
  );
};

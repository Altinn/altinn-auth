import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { DsAlert, DsHeading, DsParagraph } from '@altinn/altinn-components';

import { getActionError } from '@/resources/hooks/useActionError';
import { useAddMaskinportenSupplierMutation } from '@/rtk/features/maskinportenApi';
import { PartyType, type PartyEntity } from '@/dataObjects/dtos/Party';

import { usePartyRepresentation } from '../common/PartyRepresentationContext/PartyRepresentationContext';
import { AddUserDialog } from '../common/AddUserForm/AddUserDialog';
import { AddUserForm } from '../common/AddUserForm/AddUserForm';
import type { Recipient } from '../common/AddUserForm/recipient';
import { SubmitErrorAlert, type SubmitError } from '../common/AddUserForm/SubmitErrorAlert';

interface AddSupplierButtonProps {
  party: string;
  onComplete: (user: PartyEntity) => void;
}

export const AddSupplierButton = ({ party, onComplete }: AddSupplierButtonProps) => {
  const { t } = useTranslation();
  const { actingParty } = usePartyRepresentation();
  const [submitError, setSubmitError] = useState<SubmitError | null>(null);
  const [addSupplier, { isLoading: isSubmitting }] = useAddMaskinportenSupplierMutation();

  const handleAddSupplier = async (recipient: Recipient, close: () => void) => {
    if (recipient.kind !== PartyType.Organization) {
      return;
    }
    setSubmitError(null);
    try {
      await addSupplier({
        party,
        supplier: recipient.organization.organizationIdentifier,
      }).unwrap();
    } catch (error: unknown) {
      setSubmitError({ error: getActionError(error), recipientKind: PartyType.Organization });
      return;
    }
    close();
    onComplete({
      name: recipient.organization.name,
      type: PartyType.Organization,
      isDeleted: false,
      id: recipient.organization.id,
      organizationIdentifier: recipient.organization.organizationIdentifier,
    });
  };

  return (
    <AddUserDialog
      triggerLabel={t('maskinporten_page.add_supplier_button')}
      triggerVariant='secondary'
      onClose={() => setSubmitError(null)}
    >
      {({ headingId, close }) => (
        <AddUserForm
          heading={t('maskinporten_page.add_supplier_button')}
          headingId={headingId}
          recipientKinds={[
            {
              type: PartyType.Organization,
              submitLabel: t('new_user_modal.add_org_button'),
              ownOrgNumber: actingParty?.organizationIdentifier ?? undefined,
              ownOrgWarning: (
                <DsAlert
                  data-size='sm'
                  data-color='warning'
                >
                  <DsHeading
                    data-size='xs'
                    level={3}
                  >
                    {t('maskinporten_page.own_org_number_warning')}
                  </DsHeading>
                  <DsParagraph data-size='sm'>
                    {t('maskinporten_page.own_org_number_warning_body')}
                  </DsParagraph>
                </DsAlert>
              ),
            },
          ]}
          isSubmitting={isSubmitting}
          onSubmit={(recipient) => void handleAddSupplier(recipient, close)}
        >
          <SubmitErrorAlert submitError={submitError} />
        </AddUserForm>
      )}
    </AddUserDialog>
  );
};

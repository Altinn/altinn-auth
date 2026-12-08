import type { DsButtonProps } from '@altinn/altinn-components';
import { DsButton, DsParagraph } from '@altinn/altinn-components';
import { t } from 'i18next';
import { Trans } from 'react-i18next';
import { useState } from 'react';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';

import { usePartyRepresentation } from '../../PartyRepresentationContext/PartyRepresentationContext';
import { ConfirmDialog } from '../../ConfirmDialog/ConfirmDialog';

interface PackageIsPartiallyDeletableAlertProps {
  confirmAction: () => void;
  triggerButtonProps: DsButtonProps;
}

export const PackageIsPartiallyDeletableAlert = ({
  confirmAction,
  triggerButtonProps,
}: PackageIsPartiallyDeletableAlertProps) => {
  const { toParty } = usePartyRepresentation();
  const [open, setOpen] = useState(false);
  return (
    <>
      <DsButton
        {...triggerButtonProps}
        onClick={() => setOpen(!open)}
      >
        {t('common.delete_poa')}
      </DsButton>
      <ConfirmDialog
        open={open}
        heading={t('delegation_modal.partial_deletion_message.heading')}
        confirmLabel={t('common.delete')}
        onConfirm={confirmAction}
        onCancel={() => setOpen(false)}
      >
        <Trans
          i18nKey={'delegation_modal.partial_deletion_message.body'}
          values={{
            to_name: formatEntityDisplayName(toParty),
          }}
          components={{
            p: <DsParagraph data-size='sm'></DsParagraph>,
          }}
        />
      </ConfirmDialog>
    </>
  );
};

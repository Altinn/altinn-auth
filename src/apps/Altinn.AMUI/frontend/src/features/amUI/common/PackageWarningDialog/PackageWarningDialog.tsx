import { Trans, useTranslation } from 'react-i18next';
import { DsParagraph } from '@altinn/altinn-components';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import type { PartyEntity } from '@/dataObjects/dtos/Party';

import { ConfirmDialog } from '../ConfirmDialog/ConfirmDialog';

import type { PendingPackageAction } from './packageWarning';

interface PackageWarningDialogProps {
  pending: PendingPackageAction | null;
  onConfirm: () => void;
  onCancel: () => void;
}

const displayName = (party: PartyEntity) => formatEntityDisplayName(party);

export const PackageWarningDialog = ({
  pending,
  onConfirm,
  onCancel,
}: PackageWarningDialogProps) => {
  const { t } = useTranslation();

  return (
    <ConfirmDialog
      open={!!pending}
      heading={t('delegation_modal.package_warning.heading')}
      confirmLabel={pending ? t(`delegation_modal.package_warning.${pending.action}.confirm`) : ''}
      confirmColor='accent'
      onConfirm={onConfirm}
      onCancel={onCancel}
    >
      {pending && (
        <Trans
          i18nKey={`delegation_modal.package_warning.${pending.action}.${pending.warning}`}
          values={{
            package_name: pending.accessPackage.name,
            from_name: displayName(pending.fromParty),
            to_name: displayName(pending.toParty),
          }}
          components={{ p: <DsParagraph data-size='sm' /> }}
        />
      )}
    </ConfirmDialog>
  );
};

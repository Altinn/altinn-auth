import { useState } from 'react';
import { Trans, useTranslation } from 'react-i18next';
import { DsParagraph } from '@altinn/altinn-components';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';

import { ConfirmDialog } from '../ConfirmDialog/ConfirmDialog';

import { getPackageWarning, type PendingPackageAction } from './packageWarning';

export const usePackageWarningDialog = () => {
  const { t } = useTranslation();
  const [pending, setPending] = useState<{
    action: PendingPackageAction;
    onConfirm: () => void;
  } | null>(null);
  const action = pending?.action;

  const confirm = () => {
    const current = pending;
    setPending(null);
    current?.onConfirm();
  };

  const packageWarningDialog = (
    <ConfirmDialog
      open={!!action}
      heading={t('delegation_modal.package_warning.heading')}
      confirmLabel={action ? t(`delegation_modal.package_warning.${action.action}.confirm`) : ''}
      confirmColor='accent'
      onConfirm={confirm}
      onCancel={() => setPending(null)}
    >
      {action && (
        <Trans
          i18nKey={`delegation_modal.package_warning.${action.action}.${action.warning}`}
          values={{
            package_name: action.accessPackage.name,
            from_name: formatEntityDisplayName(action.fromParty),
            to_name: formatEntityDisplayName(action.toParty),
          }}
          components={{ p: <DsParagraph data-size='sm' /> }}
        />
      )}
    </ConfirmDialog>
  );

  // Runs `onConfirm` immediately when the package/party combination needs no warning; otherwise
  // shows the warning dialog and runs it only if the user confirms.
  const confirmPackageAction = (
    action: Omit<PendingPackageAction, 'warning'>,
    onConfirm: () => void,
  ) => {
    const warning = getPackageWarning(action.accessPackage, action.fromParty, action.toParty);
    if (warning) {
      setPending({ action: { ...action, warning }, onConfirm });
    } else {
      onConfirm();
    }
  };

  return { confirmPackageAction, packageWarningDialog };
};

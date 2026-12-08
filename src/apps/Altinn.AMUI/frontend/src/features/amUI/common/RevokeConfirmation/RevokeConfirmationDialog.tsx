import { Trans, useTranslation } from 'react-i18next';
import { DsParagraph } from '@altinn/altinn-components';

import { ConfirmDialog } from '../ConfirmDialog/ConfirmDialog';

export interface RevokedPoa {
  name: string;
  toName: string;
}

interface RevokeConfirmationDialogProps {
  open: boolean;
  poa?: RevokedPoa;
  onConfirm: () => void;
  onCancel: () => void;
}

export const RevokeConfirmationDialog = ({
  open,
  poa,
  onConfirm,
  onCancel,
}: RevokeConfirmationDialogProps) => {
  const { t } = useTranslation();

  return (
    <ConfirmDialog
      open={open}
      heading={
        poa ? (
          <Trans
            i18nKey='revoke_confirmation.heading_for'
            values={{ name: poa.name, to_name: poa.toName }}
            components={{ b: <strong /> }}
          />
        ) : (
          t('common.confirm_delete_heading')
        )
      }
      confirmLabel={t('common.yes_delete')}
      onConfirm={onConfirm}
      onCancel={onCancel}
    >
      <DsParagraph data-size='sm'>{t('revoke_confirmation.cannot_redelegate')}</DsParagraph>
    </ConfirmDialog>
  );
};

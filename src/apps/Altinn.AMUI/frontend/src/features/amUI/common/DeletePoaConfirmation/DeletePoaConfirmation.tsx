import { useTranslation } from 'react-i18next';
import { MinusCircleIcon } from '@navikt/aksel-icons';
import { useState } from 'react';
import { DsButton, DsParagraph } from '@altinn/altinn-components';

import { ConfirmDialog } from '../ConfirmDialog/ConfirmDialog';

import classes from './DeletePoaConfirmation.module.css';

export interface DeletePoaConfirmationProps {
  warningText: string;
  handleDeletion: () => void;
  isDeleteLoading?: boolean;
  color?: 'danger' | 'neutral';
  size?: 'xs' | 'sm' | 'md' | 'lg';
  variant?: 'primary' | 'secondary' | 'tertiary';
  icon?: boolean;
  disabled?: boolean;
}

export const DeletePoaConfirmation = ({
  warningText,
  handleDeletion,
  isDeleteLoading = false,
  color = 'danger',
  size = 'sm',
  variant = 'secondary',
  icon = false,
  disabled = false,
}: DeletePoaConfirmationProps) => {
  const { t } = useTranslation();
  const [open, setOpen] = useState(false);

  return (
    <div className={classes.container}>
      <DsButton
        data-color={color}
        data-size={size}
        variant={variant}
        loading={isDeleteLoading}
        disabled={isDeleteLoading || disabled}
        onClick={() => setOpen(true)}
      >
        {icon && <MinusCircleIcon />}
        {t('common.delete_poa')}
      </DsButton>
      <ConfirmDialog
        open={open}
        heading={t('common.confirm_delete_heading')}
        confirmLabel={t('common.yes_delete')}
        onConfirm={() => {
          handleDeletion();
          setOpen(false);
        }}
        onCancel={() => setOpen(false)}
      >
        <DsParagraph>{warningText}</DsParagraph>
      </ConfirmDialog>
    </div>
  );
};

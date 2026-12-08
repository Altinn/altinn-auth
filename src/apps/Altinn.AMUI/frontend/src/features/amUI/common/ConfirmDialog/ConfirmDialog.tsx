import { useId } from 'react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { DsAlert, DsButton, DsDialog, DsHeading, DsParagraph } from '@altinn/altinn-components';

import classes from './ConfirmDialog.module.css';

export interface ConfirmDialogProps {
  open: boolean;
  heading: ReactNode;
  /** The body of the dialog, rendered between the heading and the buttons */
  children?: ReactNode;
  confirmLabel: string;
  confirmColor?: 'danger' | 'accent';
  /** Defaults to "Cancel" */
  cancelLabel?: string;
  /** Shows a spinner on the confirm button and disables the cancel button */
  isLoading?: boolean;
  /** Inline text shown in a danger alert above the buttons */
  error?: ReactNode;
  className?: string;
  onConfirm: () => void;
  /** Called by the cancel button, the close button, Esc and a click on the backdrop */
  onCancel: () => void;
}

export const ConfirmDialog = ({
  open,
  heading,
  children,
  confirmLabel,
  confirmColor = 'danger',
  cancelLabel,
  isLoading = false,
  error,
  className,
  onConfirm,
  onCancel,
}: ConfirmDialogProps) => {
  const { t } = useTranslation();
  const headingId = useId();

  return (
    <DsDialog.TriggerContext>
      <DsDialog
        open={open}
        closedby='any'
        closeButton={t('common.close')}
        onClose={onCancel}
        aria-labelledby={headingId}
        className={className}
      >
        <div className={classes.content}>
          <DsHeading
            id={headingId}
            level={2}
            data-size='xs'
          >
            TEST {heading}
          </DsHeading>
          {children}
          {error && (
            <DsAlert data-color='danger'>
              <DsParagraph>{error}</DsParagraph>
            </DsAlert>
          )}
          <div className={classes.buttons}>
            <DsButton
              data-color={confirmColor}
              onClick={onConfirm}
              loading={isLoading}
            >
              {confirmLabel}
            </DsButton>
            <DsButton
              variant='secondary'
              onClick={onCancel}
              disabled={isLoading}
            >
              {cancelLabel ?? t('common.cancel')}
            </DsButton>
          </div>
        </div>
      </DsDialog>
    </DsDialog.TriggerContext>
  );
};

import React, { useCallback, useState } from 'react';
import { DsButton, DsParagraph } from '@altinn/altinn-components';
import { TrashIcon } from '@navikt/aksel-icons';
import { useTranslation } from 'react-i18next';

import { ConfirmDialog } from '../ConfirmDialog/ConfirmDialog';

interface DeleteClientProviderModalProps {
  triggerLabel: string;
  heading: string;
  body: string;
  confirmLabel: string;
  onConfirm: () => Promise<void>;
  disabled?: boolean;
  errorMessage?: string;
  /*** Shown before the trigger label. A trash can unless something else is given */
  triggerIcon?: React.ReactNode;
}

export const DeleteClientProviderModal = ({
  triggerLabel,
  heading,
  body,
  confirmLabel,
  onConfirm,
  disabled = false,
  errorMessage,
  triggerIcon = <TrashIcon aria-hidden='true' />,
}: DeleteClientProviderModalProps) => {
  const { t } = useTranslation();
  const [open, setOpen] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [hasError, setHasError] = useState(false);

  const onConfirmDelete = useCallback(async () => {
    if (isSubmitting) {
      return;
    }
    setHasError(false);
    setIsSubmitting(true);

    try {
      await onConfirm();
      setOpen(false);
    } catch {
      setHasError(true);
    } finally {
      setIsSubmitting(false);
    }
  }, [isSubmitting, onConfirm]);

  return (
    <>
      <DsButton
        variant='tertiary'
        data-size='sm'
        disabled={disabled}
        onClick={() => {
          setHasError(false);
          setOpen(true);
        }}
      >
        {triggerIcon}
        {triggerLabel}
      </DsButton>
      <ConfirmDialog
        open={open}
        heading={heading}
        confirmLabel={confirmLabel}
        isLoading={isSubmitting}
        error={hasError ? (errorMessage ?? t('common.general_error_paragraph')) : undefined}
        onConfirm={onConfirmDelete}
        onCancel={() => setOpen(false)}
      >
        <DsParagraph>{body}</DsParagraph>
      </ConfirmDialog>
    </>
  );
};

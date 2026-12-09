import { useId, useState } from 'react';
import type { ReactNode } from 'react';
import { DsButton, DsDialog, type DsButtonProps } from '@altinn/altinn-components';
import { PlusIcon } from '@navikt/aksel-icons';

export interface AddUserDialogApi {
  /** Give this to the dialog's heading as its id; the dialog is labelled by it */
  headingId: string;
  /** Closes the dialog, unmounts the body and calls onClose */
  close: () => void;
}

interface AddUserDialogProps {
  triggerLabel: string;
  triggerVariant?: 'primary' | 'secondary';
  /** Extra props for the trigger button, such as data-color and data-size */
  triggerProps?: Omit<DsButtonProps, 'onClick' | 'children' | 'variant'>;
  /** Called whenever the dialog closes, so the caller can reset its own state */
  onClose?: () => void;
  /** The body, mounted only while the dialog is open */
  children: (api: AddUserDialogApi) => ReactNode;
}

/**
 * A "+ Add …" button and the dialog it opens. The body is mounted only while the dialog is open,
 * so state kept inside the body starts fresh every time it opens.
 */
export const AddUserDialog = ({
  triggerLabel,
  triggerVariant = 'primary',
  triggerProps,
  onClose,
  children,
}: AddUserDialogProps) => {
  const headingId = useId();
  const [isOpen, setIsOpen] = useState(false);

  // Also runs on Esc, a click on the backdrop and the dialog's own close, through onClose below.
  const close = () => {
    setIsOpen(false);
    onClose?.();
  };

  return (
    <>
      <DsButton
        {...triggerProps}
        variant={triggerVariant}
        onClick={() => setIsOpen(true)}
      >
        <PlusIcon aria-hidden='true' />
        {triggerLabel}
      </DsButton>
      <DsDialog
        open={isOpen}
        closedby='any'
        aria-labelledby={headingId}
        onClose={close}
      >
        {isOpen && children({ headingId, close })}
      </DsDialog>
    </>
  );
};

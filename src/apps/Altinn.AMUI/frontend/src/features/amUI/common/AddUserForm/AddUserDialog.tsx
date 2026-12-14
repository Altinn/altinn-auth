import { useId, useState } from 'react';
import type { ReactNode } from 'react';
import { DsButton, DsDialog, type DsButtonProps } from '@altinn/altinn-components';
import { PlusIcon } from '@navikt/aksel-icons';

export interface AddUserDialogApi {
  /** Give this to the dialog's heading as its id; the dialog is labelled by it */
  headingId: string;
  /**
   * Closes the dialog and unmounts the body. Only closes the opening it was handed to: once the
   * dialog has been dismissed and opened again, calling it does nothing.
   */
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
  // Each opening gets its own id, so a request that finishes after its dialog was dismissed cannot
  // close the dialog the user has opened since.
  const [opening, setOpening] = useState({ id: 0, isOpen: false });

  const open = () => setOpening((current) => ({ id: current.id + 1, isOpen: true }));
  const closeOpening = (id: number) => {
    setOpening((current) =>
      current.isOpen && current.id === id ? { ...current, isOpen: false } : current,
    );
    onClose?.();
  };

  return (
    <>
      <DsButton
        {...triggerProps}
        variant={triggerVariant}
        onClick={open}
      >
        <PlusIcon aria-hidden='true' />
        {triggerLabel}
      </DsButton>
      <DsDialog
        open={opening.isOpen}
        closedby='any'
        aria-labelledby={headingId}
        // Esc, a click on the backdrop and the dialog's own close always close the current opening.
        onClose={() => closeOpening(opening.id)}
      >
        {opening.isOpen && children({ headingId, close: () => closeOpening(opening.id) })}
      </DsDialog>
    </>
  );
};

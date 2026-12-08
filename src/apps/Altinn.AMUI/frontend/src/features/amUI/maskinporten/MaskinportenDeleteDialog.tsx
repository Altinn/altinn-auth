import { DsParagraph } from '@altinn/altinn-components';

import { ConfirmDialog } from '../common/ConfirmDialog/ConfirmDialog';

interface MaskinportenDeleteDialogProps {
  open: boolean;
  heading: string;
  body: string;
  confirmLabel: string;
  onConfirm: () => void;
  onCancel: () => void;
  isLoading: boolean;
}

export const MaskinportenDeleteDialog = ({
  open,
  heading,
  body,
  confirmLabel,
  onConfirm,
  onCancel,
  isLoading,
}: MaskinportenDeleteDialogProps) => (
  <ConfirmDialog
    open={open}
    heading={heading}
    confirmLabel={confirmLabel}
    isLoading={isLoading}
    onConfirm={onConfirm}
    onCancel={onCancel}
  >
    <DsParagraph>{body}</DsParagraph>
  </ConfirmDialog>
);

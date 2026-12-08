import { fireEvent, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import { ConfirmDialog } from './ConfirmDialog';

vi.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

const renderDialog = (props: Partial<React.ComponentProps<typeof ConfirmDialog>> = {}) => {
  const onConfirm = vi.fn();
  const onCancel = vi.fn();
  render(
    <ConfirmDialog
      open
      heading='Delete it?'
      confirmLabel='Yes, delete'
      onConfirm={onConfirm}
      onCancel={onCancel}
      {...props}
    >
      <p>This cannot be undone.</p>
    </ConfirmDialog>,
  );
  return { onConfirm, onCancel };
};

describe('ConfirmDialog', () => {
  it('uses the heading as the accessible name and renders the body', () => {
    renderDialog();
    expect(screen.getByRole('dialog', { name: 'Delete it?' })).toBeInTheDocument();
    expect(screen.getByText('This cannot be undone.')).toBeInTheDocument();
  });

  it('calls onConfirm when the confirm button is clicked', async () => {
    const { onConfirm, onCancel } = renderDialog();
    await userEvent.click(screen.getByRole('button', { name: 'Yes, delete' }));
    expect(onConfirm).toHaveBeenCalledTimes(1);
    expect(onCancel).not.toHaveBeenCalled();
  });

  it('calls onCancel when the cancel button is clicked', async () => {
    const { onConfirm, onCancel } = renderDialog();
    await userEvent.click(screen.getByRole('button', { name: 'common.cancel' }));
    expect(onCancel).toHaveBeenCalled();
    expect(onConfirm).not.toHaveBeenCalled();
  });

  it('uses a custom cancel label when given', () => {
    renderDialog({ cancelLabel: 'No, keep it' });
    expect(screen.getByRole('button', { name: 'No, keep it' })).toBeInTheDocument();
  });

  // Esc, a backdrop click and the close button all close the native dialog, which fires "close".
  // jsdom implements none of those, so the event is dispatched directly.
  it('calls onCancel when the dialog is closed natively', () => {
    const { onCancel } = renderDialog();
    fireEvent(screen.getByRole('dialog'), new Event('close'));
    expect(onCancel).toHaveBeenCalled();
  });

  it('disables the cancel button while loading', () => {
    renderDialog({ isLoading: true });
    expect(screen.getByRole('button', { name: 'common.cancel' })).toBeDisabled();
  });

  it('renders the error in an alert', () => {
    renderDialog({ error: 'Something went wrong' });
    expect(screen.getByText('Something went wrong')).toBeInTheDocument();
  });

  it('does not render an error alert without an error', () => {
    renderDialog();
    expect(screen.queryByText('Something went wrong')).not.toBeInTheDocument();
  });
});

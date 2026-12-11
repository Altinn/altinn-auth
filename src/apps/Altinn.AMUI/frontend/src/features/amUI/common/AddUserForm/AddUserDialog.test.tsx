import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import { AddUserDialog } from './AddUserDialog';

const renderDialog = (onClose = vi.fn()) => {
  const closes: Array<() => void> = [];
  render(
    <AddUserDialog
      triggerLabel='Add user'
      onClose={onClose}
    >
      {({ headingId, close }) => {
        closes.push(close);
        return (
          <>
            <h2 id={headingId}>Add a new user</h2>
            <button onClick={close}>Done</button>
          </>
        );
      }}
    </AddUserDialog>,
  );
  return { closes, onClose };
};

describe('AddUserDialog', () => {
  it('does not mount the body until the trigger is clicked', () => {
    renderDialog();
    expect(screen.queryByText('Add a new user')).not.toBeInTheDocument();
  });

  it('opens the dialog and mounts the body when the trigger is clicked', async () => {
    renderDialog();
    await userEvent.click(screen.getByRole('button', { name: 'Add user' }));
    expect(screen.getByRole('dialog', { name: 'Add a new user' })).toBeInTheDocument();
  });

  it('unmounts the body and calls onClose when close is called', async () => {
    const { onClose } = renderDialog();
    await userEvent.click(screen.getByRole('button', { name: 'Add user' }));
    await userEvent.click(screen.getByRole('button', { name: 'Done' }));
    expect(screen.queryByText('Add a new user')).not.toBeInTheDocument();
    expect(onClose).toHaveBeenCalled();
  });

  it('ignores close from an earlier opening', async () => {
    const { closes } = renderDialog();
    await userEvent.click(screen.getByRole('button', { name: 'Add user' }));
    const closeFirstOpening = closes[closes.length - 1];
    await userEvent.click(screen.getByRole('button', { name: 'Done' }));
    await userEvent.click(screen.getByRole('button', { name: 'Add user' }));

    act(() => closeFirstOpening());

    expect(screen.getByText('Add a new user')).toBeInTheDocument();
  });

  it('passes triggerProps to the trigger button', () => {
    render(
      <AddUserDialog
        triggerLabel='Add administrator'
        triggerVariant='secondary'
        triggerProps={{ 'data-size': 'sm' }}
      >
        {() => null}
      </AddUserDialog>,
    );
    expect(screen.getByRole('button', { name: 'Add administrator' })).toHaveAttribute(
      'data-size',
      'sm',
    );
  });
});

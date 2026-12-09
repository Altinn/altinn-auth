import { useRef, useState } from 'react';
import { Trans, useTranslation } from 'react-i18next';
import { DsParagraph } from '@altinn/altinn-components';

import { ConfirmDialog } from '../ConfirmDialog/ConfirmDialog';

export interface RevokedPoa {
  name: string;
  toName: string;
}

interface PendingRevoke {
  revoke: () => void;
  poa?: RevokedPoa;
}

export const useRevokeConfirmation = () => {
  const { t } = useTranslation();
  const [pending, setPending] = useState<PendingRevoke | null>(null);
  const awaitingCheck = useRef<Set<string>>(new Set());
  const poa = pending?.poa;

  const revokeConfirmationDialog = (
    <ConfirmDialog
      open={pending !== null}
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
      onConfirm={() => {
        const current = pending;
        setPending(null);
        current?.revoke();
      }}
      onCancel={() => setPending(null)}
    >
      <DsParagraph data-size='sm'>{t('revoke_confirmation.cannot_redelegate')}</DsParagraph>
    </ConfirmDialog>
  );

  // Runs `revoke` immediately when the poa can be given back again; otherwise shows the dialog and
  // runs it only if the user confirms. Repeat clicks on `key` are ignored while the check runs
  // instead of disabling the trigger, since disabling would blur it and lose focus on cancel.
  const confirmRevoke = async (
    key: string,
    canRedelegate: () => Promise<boolean>,
    revoke: () => void,
    poa?: RevokedPoa,
  ) => {
    if (awaitingCheck.current.has(key)) return;
    awaitingCheck.current.add(key);
    try {
      if (await canRedelegate()) {
        revoke();
      } else {
        setPending({ revoke, poa });
      }
    } finally {
      awaitingCheck.current.delete(key);
    }
  };

  return { confirmRevoke, revokeConfirmationDialog };
};

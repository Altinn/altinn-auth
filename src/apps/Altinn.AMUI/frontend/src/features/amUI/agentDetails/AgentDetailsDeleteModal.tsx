import React, { useCallback, useState } from 'react';
import { DsDialog } from '@altinn/altinn-components';
import { TrashIcon } from '@navikt/aksel-icons';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router';

import { PartyType } from '@/dataObjects/dtos/Party';
import { useRemoveAgentMutation } from '@/rtk/features/clientApi';

import { DeleteClientProviderModal } from '../common/DeleteClientProviderModal/DeleteClientProviderModal';
import { DeleteSystemUserModal } from '../common/DeleteUserModal/DeleteSystemUserModal';
import { usePartyRepresentation } from '../common/PartyRepresentationContext/PartyRepresentationContext';

interface AgentDetailsDeleteModalProps {
  agentId?: string;
  backUrl: string;
}

export const AgentDetailsDeleteModal = ({ agentId, backUrl }: AgentDetailsDeleteModalProps) => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { toParty, isLoading: isPartyRepresentationLoading } = usePartyRepresentation();
  const [removeAgent] = useRemoveAgentMutation();
  const [systemUserDialogVisible, setSystemUserDialogVisible] = useState(false);

  // A system user is deleted as a whole, since nobody may remove only its Agent role
  const isSystemUser =
    toParty?.type === PartyType.SystemUser && window.featureFlags.showSystemUsersAsRightHolders;

  const onConfirmDelete = useCallback(async () => {
    if (!agentId) {
      return;
    }

    await removeAgent({ to: agentId }).unwrap();
    navigate(backUrl);
  }, [agentId, backUrl, navigate, removeAgent]);

  if (isSystemUser) {
    return (
      <DsDialog.TriggerContext>
        <DsDialog.Trigger
          variant='tertiary'
          data-size='sm'
          disabled={!!isPartyRepresentationLoading}
          onClick={() => setSystemUserDialogVisible(true)}
        >
          <TrashIcon aria-hidden='true' />
          {t('delete_system_user.trigger_button')}
        </DsDialog.Trigger>
        <DsDialog
          open={systemUserDialogVisible}
          onClose={() => setSystemUserDialogVisible(false)}
          closedby='any'
          closeButton={t('common.close')}
        >
          {systemUserDialogVisible && (
            <DeleteSystemUserModal
              area='clientAdministration'
              onClose={() => setSystemUserDialogVisible(false)}
              onDeleted={() => void navigate(backUrl)}
            />
          )}
        </DsDialog>
      </DsDialog.TriggerContext>
    );
  }

  return (
    <DeleteClientProviderModal
      triggerLabel={t('client_administration_page.agent_delete_button')}
      heading={t('client_administration_page.agent_delete_heading')}
      body={t('client_administration_page.agent_delete_body')}
      confirmLabel={t('client_administration_page.agent_delete_confirm')}
      disabled={!agentId}
      onConfirm={onConfirmDelete}
    />
  );
};

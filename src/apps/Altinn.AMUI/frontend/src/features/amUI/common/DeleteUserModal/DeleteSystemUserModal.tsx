import { useState } from 'react';
import { Button, DsAlert, DsHeading, DsParagraph } from '@altinn/altinn-components';
import { Trans, useTranslation } from 'react-i18next';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import { useDeleteSystemUserFromClientAdministrationMutation } from '@/rtk/features/clientApi';
import { useDeleteSystemUserFromUsersMutation } from '@/rtk/features/connectionApi';

import { LoadingAnimation } from '../LoadingAnimation/LoadingAnimation';
import { usePartyRepresentation } from '../PartyRepresentationContext/PartyRepresentationContext';
import {
  createErrorDetails,
  TechnicalErrorParagraphs,
} from '../TechnicalErrorParagraphs/TechnicalErrorParagraphs';

import classes from './DeleteUserModal.module.css';

/**
 * Where the system user is deleted from. Access Management has one endpoint per area, each
 * requiring only the access the user needs for that area.
 */
export type DeleteSystemUserArea = 'users' | 'clientAdministration';

interface DeleteSystemUserModalProps {
  area: DeleteSystemUserArea;
  onClose: () => void;
  /** Called once the success animation has finished */
  onDeleted: () => void;
}

export const DeleteSystemUserModal = ({ area, onClose, onDeleted }: DeleteSystemUserModalProps) => {
  const { t } = useTranslation();
  // The system user is always the party receiving the rights, both on the users page and in client administration
  const { actingParty, fromParty, toParty: systemUser } = usePartyRepresentation();
  const [isSuccess, setIsSuccess] = useState(false);

  const [deleteFromUsers, usersState] = useDeleteSystemUserFromUsersMutation();
  const [deleteFromClientAdministration, clientAdministrationState] =
    useDeleteSystemUserFromClientAdministrationMutation();
  const { isLoading, isError, error } = area === 'users' ? usersState : clientAdministrationState;

  const onDeleteSystemUser = async () => {
    if (!systemUser?.id || !actingParty?.id) {
      return;
    }

    const args = { party: actingParty.id, systemUser: systemUser.id };
    try {
      await (area === 'users'
        ? deleteFromUsers(args).unwrap()
        : deleteFromClientAdministration(args).unwrap());
      setIsSuccess(true);
    } catch {
      // Error details are shown from mutation state.
    }
  };

  if (isLoading || isSuccess) {
    return (
      <LoadingAnimation
        isLoading={isLoading}
        displaySuccess={isSuccess}
        onAnimationEnd={onDeleted}
      />
    );
  }

  const errorDetails = isError ? createErrorDetails(error) : null;

  return (
    <div className={classes.modalContent}>
      <div className={classes.contentBody}>
        <DsHeading>{t('delete_system_user.heading')}</DsHeading>
        <Trans
          i18nKey='delete_system_user.message'
          values={{
            name: formatEntityDisplayName(systemUser),
            from_name: formatEntityDisplayName(fromParty),
          }}
          components={{ p: <DsParagraph data-size='sm' /> }}
        />
        {errorDetails && (
          <DsAlert
            data-size='sm'
            data-color='danger'
          >
            <TechnicalErrorParagraphs
              status={errorDetails.status}
              time={errorDetails.time}
              traceId={errorDetails.traceId}
              size='sm'
            />
          </DsAlert>
        )}
      </div>
      <div className={classes.buttons}>
        <Button
          color='danger'
          onClick={() => void onDeleteSystemUser()}
          disabled={!systemUser?.id || !actingParty?.id}
        >
          {t('delete_system_user.yes_button')}
        </Button>
        <Button
          color='neutral'
          variant='tertiary'
          onClick={onClose}
        >
          {t('common.cancel')}
        </Button>
      </div>
    </div>
  );
};

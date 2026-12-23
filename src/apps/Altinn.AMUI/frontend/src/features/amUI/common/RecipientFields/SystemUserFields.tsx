import React from 'react';
import { useTranslation } from 'react-i18next';
import { DsAlert, DsParagraph, DsSpinner, FieldsetBase, Radio } from '@altinn/altinn-components';

import {
  createErrorDetails,
  TechnicalErrorParagraphs,
} from '../TechnicalErrorParagraphs/TechnicalErrorParagraphs';
import type { SystemUserAddAs, SystemUserRecipient } from '../AddUserForm/recipient';

import { useAvailableSystemUsers } from './useAvailableSystemUsers';

export interface SystemUserFieldsProps {
  /*** What the system user is added as, which decides the ones left out */
  addAs: SystemUserAddAs;
  /*** The system user picked, or null while none is */
  value: SystemUserRecipient | null;
  onChange: (systemUser: SystemUserRecipient) => void;
  /*** Optional because a field left alone is simply enabled */
  disabled?: boolean;
}

/**
 * The system users the flow can add, as one radio group. Which ones are listed is decided by
 * useAvailableSystemUsers, so the list never offers one that is already added.
 *
 * The lookup lives here rather than in the form, so only a flow that offers the tab fetches them.
 */
export const SystemUserFields = ({ addAs, value, onChange, disabled }: SystemUserFieldsProps) => {
  const { t } = useTranslation();
  const available = useAvailableSystemUsers(addAs);

  if (available.isLoading) {
    return (
      <div>
        <DsSpinner aria-label={t('common.loading')} />
      </div>
    );
  }

  if (available.isError) {
    const errorDetails = createErrorDetails(available.error);
    return (
      <DsAlert
        role='alert'
        data-size='sm'
        data-color='danger'
      >
        <DsParagraph data-size='sm'>{t('common.general_error_paragraph')}</DsParagraph>
        {errorDetails && (
          <TechnicalErrorParagraphs
            status={errorDetails.status}
            time={errorDetails.time}
            traceId={errorDetails.traceId}
            size='sm'
          />
        )}
      </DsAlert>
    );
  }

  if (available.systemUsers.length === 0) {
    return <DsParagraph data-size='sm'>{t('new_user_modal.no_system_users')}</DsParagraph>;
  }

  return (
    <FieldsetBase
      size='sm'
      legend={t('new_user_modal.system_user_legend')}
    >
      {available.systemUsers.map((systemUser) => (
        <Radio
          key={systemUser.id}
          name='add-user-system-user'
          value={systemUser.id}
          label={systemUser.name}
          description={systemUser.systemName}
          checked={value?.id === systemUser.id}
          onChange={() => onChange({ id: systemUser.id, name: systemUser.name })}
          disabled={disabled}
        />
      ))}
    </FieldsetBase>
  );
};

import React from 'react';
import { useTranslation } from 'react-i18next';
import { DsAlert, DsParagraph } from '@altinn/altinn-components';

import { PartyType } from '@/dataObjects/dtos/Party';

import { TechnicalErrorParagraphs } from '../TechnicalErrorParagraphs/TechnicalErrorParagraphs';
import type { RecipientKind } from '../AddUserForm/recipient';

export interface NewUserAlertProps {
  /*** The technical error if one has occured */
  error?: { status: string; time: string; traceId?: string } | null;
  /*** The type of user to be added */
  userType: RecipientKind;
}

export const NewUserAlert = ({ error, userType }: NewUserAlertProps) => {
  const { t } = useTranslation();
  let errorText;

  if (error && error.status === '400' && userType === PartyType.Person) {
    errorText = (
      <DsParagraph data-size='sm'>{t('new_user_modal.not_found_error_person')}</DsParagraph>
    );
  } else if (error && error.status === '400' && userType === PartyType.Organization) {
    errorText = <DsParagraph data-size='sm'>{t('new_user_modal.not_found_error_org')}</DsParagraph>;
  } else if (error && error.status === '429') {
    errorText = (
      <DsParagraph data-size='sm'>{t('new_user_modal.too_many_requests_error')}</DsParagraph>
    );
  } else if (error) {
    errorText = (
      <>
        <DsParagraph data-size='sm'>{t('common.general_error_paragraph')}</DsParagraph>
        <TechnicalErrorParagraphs
          status={error.status}
          time={error.time}
          traceId={error.traceId}
          size='sm'
        />
      </>
    );
  }

  return (
    <DsAlert
      data-size='sm'
      data-color='danger'
    >
      {errorText}
    </DsAlert>
  );
};

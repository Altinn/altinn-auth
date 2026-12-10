import type { DsParagraphProps } from '@altinn/altinn-components';
import { DsParagraph } from '@altinn/altinn-components';
import React from 'react';
import { Trans, useTranslation } from 'react-i18next';

import { PartyType } from '@/dataObjects/dtos/Party';

const supportedErrorCodes = ['AM.VLD-00002', 'AM.VLD-00028'];

export interface ValidationErrorMessageProps {
  /*** The error code returned from backend */
  errorCode: string;
  /*** The size of the paragraph text */
  size?: DsParagraphProps['data-size'];
  /*** The type of the party the error concerns. Anything other than a person or system user is treated as an organization */
  entityType?: PartyType;
}

const entityTypeTranslationKey = (entityType?: PartyType) => {
  switch (entityType) {
    case PartyType.Person:
      return 'common.persons_lowercase';
    case PartyType.SystemUser:
      return 'common.systemuser_lowercase';
    default:
      return 'common.organizations_lowercase';
  }
};

export const ValidationErrorMessage = ({
  size = 'sm',
  errorCode,
  entityType,
}: ValidationErrorMessageProps) => {
  const { t } = useTranslation();
  const isSupported = supportedErrorCodes.includes(errorCode);
  const key = isSupported ? errorCode : 'default';

  return (
    <DsParagraph
      data-size={size}
      variant='long'
    >
      <Trans
        i18nKey={`delegation_modal.validation_error.${key}`}
        values={{ entity_type: t(entityTypeTranslationKey(entityType)) }}
      />
    </DsParagraph>
  );
};

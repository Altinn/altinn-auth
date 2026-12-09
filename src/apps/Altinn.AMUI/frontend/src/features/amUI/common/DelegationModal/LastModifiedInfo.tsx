import { DsParagraph } from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';

import type { Permissions } from '@/dataObjects/dtos/accessPackage';
import { formatDateToNorwegian } from '@/resources/utils';
import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';

import { usePartyRepresentation } from '../PartyRepresentationContext/PartyRepresentationContext';

import classes from './DelegationModal.module.css';

interface LastModifiedInfoProps {
  permissions?: Permissions[];
}

export const LastModifiedInfo = ({ permissions }: LastModifiedInfoProps) => {
  const { t } = useTranslation();
  const { fromParty } = usePartyRepresentation();
  // Only the direct permission, as in isInherited.
  const permission = permissions?.find(
    (p) =>
      p.lastModified &&
      p.role?.code === 'rettighetshaver' &&
      !p.via &&
      p.from?.id === fromParty?.id,
  );

  if (!permission?.lastModified) {
    return null;
  }

  const date = formatDateToNorwegian(permission.lastModified);

  return (
    <DsParagraph
      data-size='sm'
      className={classes.lastModified}
    >
      {permission.lastModifiedBy
        ? t('delegation_modal.last_modified_by', {
            name: formatEntityDisplayName(permission.lastModifiedBy),
            date,
          })
        : t('delegation_modal.last_modified', { date })}
    </DsParagraph>
  );
};

import { Button } from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';

import { type PartyEntity } from '@/dataObjects/dtos/Party';

import classes from './DeleteUserModal.module.css';

interface DeleteSystemUserModalProps {
  party?: PartyEntity;
  onClose: () => void;
}

// TODO; also use in client delegations
export const DeleteSystemUserModal = ({ party, onClose }: DeleteSystemUserModalProps) => {
  const { t } = useTranslation();

  const onDeleteUser = () => {};

  return (
    <>
      <div>
        Hvis du sletter systembrukeren, vil alle fullmakter og alle dens fullmakter hos klienter vil
        bli slettet.
      </div>
      <div className={classes.buttons}>
        <Button
          color='danger'
          onClick={onDeleteUser}
        >
          {t('delete_user.yes_button')}
        </Button>
        <Button
          color='neutral'
          variant='tertiary'
          onClick={onClose}
        >
          {t('common.cancel')}
        </Button>
      </div>
    </>
  );
};

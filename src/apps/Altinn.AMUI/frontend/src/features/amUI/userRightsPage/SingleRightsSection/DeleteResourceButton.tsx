import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, useSnackbar } from '@altinn/altinn-components';
import { MinusCircleIcon } from '@navikt/aksel-icons';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import type { ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';
import { useRevokeResource } from '@/resources/hooks/useRevokeResource';

import { usePartyRepresentation } from '../../common/PartyRepresentationContext/PartyRepresentationContext';

import classes from './DeleteResourceButton.module.css';

interface DeleteResourceButton {
  resource: ServiceResource;
  disabled?: boolean;
  onSuccess?: () => void;
  onError?: () => void;
  confirmDelete: (resource: ServiceResource, deleteResource: () => void) => void;
}

export const DeleteResourceButton = ({
  resource,
  disabled = false,
  onSuccess,
  onError,
  confirmDelete,
}: DeleteResourceButton) => {
  const { t } = useTranslation();
  const { openSnackbar } = useSnackbar();
  const { fromParty, toParty } = usePartyRepresentation();
  const revoke = useRevokeResource();
  const [isLoading, setIsLoading] = useState(false);

  const snackbar = (isSuccessful: boolean) => {
    const color: 'success' | 'danger' = isSuccessful ? 'success' : 'danger';
    const snackbarData = {
      message: t(
        isSuccessful
          ? 'single_rights.delete_singleRight_success_message'
          : 'single_rights.delete_singleRight_error_message',
        {
          resourceTitle: resource.title,
          name: formatEntityDisplayName(toParty),
        },
      ),
      color,
    };
    openSnackbar(snackbarData);
  };

  const deleteResource = () => {
    setIsLoading(true);
    revoke(
      resource.identifier,
      () => {
        setIsLoading(false);
        snackbar(true);
        onSuccess?.();
      },
      () => {
        setIsLoading(false);
        snackbar(false);
        onError?.();
      },
    );
  };

  return (
    fromParty &&
    toParty && (
      <Button
        aria-label={t('common.delete_poa_for', {
          poa_object: resource.title,
        })}
        variant='tertiary'
        data-size='sm'
        className={classes.deleteButton}
        disabled={disabled || isLoading}
        onClick={() => confirmDelete(resource, deleteResource)}
      >
        <MinusCircleIcon aria-hidden='true' />
        {t('common.delete_poa')}
      </Button>
    )
  );
};

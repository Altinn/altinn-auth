import { useEffect, useMemo, useState } from 'react';
import { useDispatch } from 'react-redux';
import { DsDialog } from '@altinn/altinn-components';
import { TrashIcon } from '@navikt/aksel-icons';
import { useTranslation } from 'react-i18next';

import { roleApi, useGetRolePermissionsQuery } from '@/rtk/features/roleApi';
import { accessPackageApi, useGetUserDelegationsQuery } from '@/rtk/features/accessPackageApi';
import { useGetSingleRightsForRightholderQuery } from '@/rtk/features/singleRights/singleRightsApi';
import { isRightsLocked } from '@/resources/utils/reporteeUtils';
import { PartyType } from '@/dataObjects/dtos/Party';

import { usePartyRepresentation } from '../PartyRepresentationContext/PartyRepresentationContext';

import {
  AGENT_ROLE,
  getDeleteUserDialogModelFromStatus,
  getDeletionStatus,
  getNonDeletableReasons,
  getViaParties,
} from './deletionModalUtils';
import { DeleteUserModalContent } from './DeleteUserModalContent';
import { DeleteSystemUserModal } from './DeleteSystemUserModal';

export type DeleteUserDirection = 'to' | 'from';

export interface DeleteUserModalProps {
  direction?: DeleteUserDirection;
}

export const DeleteUserModal = ({ direction = 'to' }: DeleteUserModalProps) => {
  const {
    fromParty,
    toParty,
    actingParty,
    selfParty,
    isLoading: isPartyRepresentationLoading,
  } = usePartyRepresentation();
  const { t } = useTranslation();
  const dispatch = useDispatch();
  const [dialogVisible, setDialogVisible] = useState(false);

  const targetPartyUuid = direction === 'to' ? toParty?.id : fromParty?.id;
  const targetParty = direction === 'to' ? toParty : fromParty;
  // The "yourself" texts only fit when the logged-in user is the one losing access
  const viewingYourself =
    !!selfParty?.id && targetPartyUuid === selfParty.id && toParty?.id === selfParty.id;

  const isSystemUser =
    targetParty?.type === PartyType.SystemUser && window.featureFlags.showSystemUsersAsRightHolders;
  const skip = !fromParty?.id || !toParty?.id || !actingParty?.id || isSystemUser;

  useEffect(() => {
    if (dialogVisible) {
      dispatch(roleApi.util.invalidateTags(['role-permissions', 'roles']));
      dispatch(accessPackageApi.util.invalidateTags(['AccessPackages']));
    }
  }, [dialogVisible, dispatch]);

  const { data: rolePermissions, isLoading: isRolePermissionsLoading } = useGetRolePermissionsQuery(
    {
      from: fromParty?.id ?? '',
      to: toParty?.id ?? '',
      party: actingParty?.id ?? '',
    },
    { skip },
  );

  const { data: packageDelegations, isLoading: isPackagesLoading } = useGetUserDelegationsQuery(
    {
      from: fromParty?.id ?? '',
      to: toParty?.id ?? '',
      party: actingParty?.id ?? '',
    },
    { skip },
  );

  const { data: resourceDelegations, isLoading: isResourcesLoading } =
    useGetSingleRightsForRightholderQuery(
      {
        actingParty: actingParty?.id ?? '',
        from: fromParty?.id ?? '',
        to: toParty?.id ?? '',
      },
      { skip },
    );

  const clientDelegationPermissions = [
    ...Object.values(packageDelegations ?? {}).flat(),
    ...(resourceDelegations ?? []),
  ]
    .flatMap(({ permissions }) => permissions ?? [])
    .filter((permission) => permission.viaRole?.code === AGENT_ROLE);
  const hasClientDelegation = clientDelegationPermissions.length > 0;

  const status = getDeletionStatus(
    rolePermissions,
    viewingYourself,
    direction === 'from',
    hasClientDelegation,
  );
  const nonDeletableReasons = getNonDeletableReasons(rolePermissions, hasClientDelegation);
  const viaParties = getViaParties(rolePermissions, clientDelegationPermissions);

  if (isRightsLocked(toParty)) {
    return null;
  }
  const dialogModel = useMemo(
    () => getDeleteUserDialogModelFromStatus({ status, nonDeletableReasons }),
    [nonDeletableReasons, status],
  );

  return (
    <DsDialog.TriggerContext>
      <DsDialog.Trigger
        onClick={() => {
          setDialogVisible(true);
        }}
        data-size='sm'
        variant='tertiary'
        disabled={!!isPartyRepresentationLoading}
      >
        <TrashIcon
          style={{ fontSize: '1.4rem' }}
          aria-hidden='true'
        />
        {isSystemUser ? 'Slett systembruker' : t(dialogModel.textKeys.triggerButtonKey)}
      </DsDialog.Trigger>
      <DsDialog
        open={dialogVisible}
        onClose={() => setDialogVisible(false)}
        closedby='any'
        closeButton={t('common.close')}
      >
        {isSystemUser ? (
          <DeleteSystemUserModal
            onClose={() => setDialogVisible(false)}
            party={targetParty}
          />
        ) : (
          <DeleteUserModalContent
            dialogModel={dialogModel}
            viaParties={viaParties}
            isRolePermissionsLoading={
              isRolePermissionsLoading || isPackagesLoading || isResourcesLoading
            }
            onClose={() => setDialogVisible(false)}
          />
        )}
      </DsDialog>
    </DsDialog.TriggerContext>
  );
};

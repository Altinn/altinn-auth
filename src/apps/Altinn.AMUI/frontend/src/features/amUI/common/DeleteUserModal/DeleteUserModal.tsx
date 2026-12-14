import { useGetRolePermissionsQuery } from '@/rtk/features/roleApi';
import { useGetUserDelegationsQuery } from '@/rtk/features/accessPackageApi';
import { useGetSingleRightsForRightholderQuery } from '@/rtk/features/singleRights/singleRightsApi';
import { isRightsLocked } from '@/resources/utils/reporteeUtils';
import { PartyType } from '@/dataObjects/dtos/Party';

import { usePartyRepresentation } from '../PartyRepresentationContext/PartyRepresentationContext';

import {
  AGENT_ROLE,
  getDeletionStatus,
  getNonDeletableReasons,
  getViaParties,
} from './deletionModalUtils';
import { DeleteUserModalContent } from './DeleteUserModalContent';

export type DeleteUserDirection = 'to' | 'from';

export interface DeleteUserModalProps {
  direction?: DeleteUserDirection;
}

export const DeleteUserModal = ({ direction = 'to' }: DeleteUserModalProps) => {
  const { fromParty, toParty, actingParty, selfParty } = usePartyRepresentation();

  const targetPartyUuid = direction === 'to' ? toParty?.id : fromParty?.id;
  // The "yourself" texts only fit when the logged-in user is the one losing access
  const viewingYourself =
    !!selfParty?.id && targetPartyUuid === selfParty.id && toParty?.id === selfParty.id;

  const skip = !fromParty?.id || !toParty?.id || !actingParty?.id;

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
    <DeleteUserModalContent
      status={status}
      nonDeletableReasons={nonDeletableReasons}
      viaParties={viaParties}
      isRolePermissionsLoading={isRolePermissionsLoading || isPackagesLoading || isResourcesLoading}
    />
  );
};

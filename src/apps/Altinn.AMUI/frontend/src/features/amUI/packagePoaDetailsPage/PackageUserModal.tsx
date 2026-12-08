import { forwardRef, useImperativeHandle, useMemo, useRef, useState } from 'react';
import { DsDialog } from '@altinn/altinn-components';

import type { AccessPackage } from '@/rtk/features/accessPackageApi';
import type { ActionError } from '@/resources/hooks/useActionError';
import { isRightsLocked } from '@/resources/utils/reporteeUtils';

import type { UserActionTarget } from '../common/UserSearch/types';
import { usePartyRepresentation } from '../common/PartyRepresentationContext/PartyRepresentationContext';
import { getInheritedStatus } from '../common/useInheritedStatus';
import { PartyInfo } from '../common/DelegationModal/Party/PartyInfo';
import classes from '../common/DelegationModal/DelegationModal.module.css';

const SUCCESS_ANIMATION_DURATION = 2000;

export interface PackageUserModalHandle {
  open: (user: UserActionTarget) => void;
  showSuccess: () => void;
  // Shows a failed delegate/revoke in the dialog, opening it for the user first if the action was
  // taken from the list.
  showError: (user: UserActionTarget, error: ActionError) => void;
}

interface PackageUserModalProps {
  accessPackage?: AccessPackage;
  isActionLoading: boolean;
  isFetching?: boolean;
  // Omit when delegation isn't available; the dialog then only offers revoke.
  onDelegate?: (user: UserActionTarget) => void;
  onRevoke: (user: UserActionTarget) => void;
  // Called when the dialog closes, with the user it was showing, so the caller can restore focus to
  // the originating list row (or its fallback if the row was just revoked away).
  onClosed?: (user: UserActionTarget) => void;
}

export const PackageUserModal = forwardRef<PackageUserModalHandle, PackageUserModalProps>(
  ({ accessPackage, isActionLoading, isFetching, onDelegate, onRevoke, onClosed }, ref) => {
    const { fromParty } = usePartyRepresentation();
    const dialogRef = useRef<HTMLDialogElement>(null);
    const [selectedUser, setSelectedUser] = useState<UserActionTarget | null>(null);
    const [actionSuccess, setActionSuccess] = useState(false);
    const [actionError, setActionError] = useState<ActionError | null>(null);

    useImperativeHandle(ref, () => ({
      open: (user) => {
        setSelectedUser(user);
        dialogRef.current?.showModal();
      },
      showSuccess: () => {
        setActionError(null);
        setActionSuccess(true);
        setTimeout(() => setActionSuccess(false), SUCCESS_ANIMATION_DURATION);
      },
      showError: (user, error) => {
        // The error is about this user, even if the dialog was opened on someone else meanwhile.
        setSelectedUser(user);
        setActionError(error);
        setActionSuccess(false);
        if (!dialogRef.current?.open) {
          dialogRef.current?.showModal();
        }
      },
    }));

    const selectedUserPermissions = useMemo(
      () =>
        accessPackage?.permissions?.filter(
          (permission) => permission.to?.id === selectedUser?.id,
        ) ?? [],
      [accessPackage?.permissions, selectedUser?.id],
    );

    const selectedUserHasAccess = selectedUserPermissions.length > 0;
    // Inherited access and locked rights (system users locked by the vendor) can't be changed here
    const selectedUserIsEditable = !selectedUser?.isInherited && !isRightsLocked(selectedUser);

    const selectedUserInheritedStatus = useMemo(
      () =>
        getInheritedStatus({
          permissions: selectedUserPermissions,
          toParty: selectedUser ?? undefined,
          fromParty,
        }),
      [selectedUserPermissions, selectedUser, fromParty],
    );

    return (
      <DsDialog
        ref={dialogRef}
        className={classes.modalDialog}
        closedby='any'
        onClose={() => {
          if (selectedUser) {
            onClosed?.(selectedUser);
          }
          setSelectedUser(null);
          setActionSuccess(false);
          setActionError(null);
        }}
      >
        <div className={classes.content}>
          {selectedUser && accessPackage && (
            <PartyInfo
              party={selectedUser}
              accessPackage={accessPackage}
              userHasAccess={selectedUserHasAccess}
              inheritedStatus={selectedUserInheritedStatus}
              isLoading={isActionLoading}
              isFetching={isFetching}
              isSuccess={actionSuccess}
              error={actionError}
              onDelegate={
                selectedUserIsEditable && onDelegate
                  ? () => {
                      setActionError(null);
                      onDelegate(selectedUser);
                    }
                  : undefined
              }
              onRevoke={
                selectedUserIsEditable
                  ? () => {
                      setActionError(null);
                      onRevoke(selectedUser);
                    }
                  : undefined
              }
            />
          )}
        </div>
      </DsDialog>
    );
  },
);

PackageUserModal.displayName = 'PackageUserModal';

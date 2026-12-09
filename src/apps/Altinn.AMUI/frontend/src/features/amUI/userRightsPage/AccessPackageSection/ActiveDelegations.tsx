import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useLocation, useNavigate } from 'react-router';

import type { AccessPackage } from '@/rtk/features/accessPackageApi';

import { AccessPackageList } from '../../common/AccessPackageList/AccessPackageList';
import { useAreaPackageList } from '../../common/AccessPackageList/useAreaPackageList';
import { type DelegationAction, EditModal } from '../../common/DelegationModal/EditModal';
import { AccessPackageInfo } from '../../common/DelegationModal/AccessPackages/AccessPackageInfo';
import { usePartyRepresentation } from '../../common/PartyRepresentationContext/PartyRepresentationContext';
import { useDelegationModalContext } from '../../common/DelegationModal/DelegationModalContext';
import {
  RestoreFocusFallback,
  RestoreFocusProvider,
  useRestoreFocus,
} from '../../common/RestoreFocus';

interface ActiveDelegationsProps {
  searchString?: string;
  serviceOwners?: string[];
  availableActions: DelegationAction[];
}

export const ActiveDelegations = ({
  searchString,
  serviceOwners,
  availableActions,
}: ActiveDelegationsProps) => {
  const modalRef = useRef<HTMLDialogElement>(null);
  const [modalItem, setModalItem] = useState<AccessPackage | undefined>(undefined);
  const { setActionError } = useDelegationModalContext();
  const { isLoading } = usePartyRepresentation();
  const { t } = useTranslation();
  const restoreFocus = useRestoreFocus();
  const isSearching = !!searchString || !!serviceOwners?.length;

  // A package link in the service dialog sends the package id in the router state
  const location = useLocation();
  const navigate = useNavigate();
  const linkedPackageId = (location.state as { packageId?: string } | null)?.packageId;
  const { assignedAreas, allPackageAreas, activeDelegations } = useAreaPackageList({
    showAllPackages: true,
    filterByType: false,
  });
  const linkedPackage =
    linkedPackageId && allPackageAreas && activeDelegations
      ? (assignedAreas
          .flatMap((area) => area.packages.assigned)
          .find((pkg) => pkg.id === linkedPackageId) ??
        allPackageAreas
          ?.flatMap((area) => area.accessPackages)
          .find((pkg) => pkg.id === linkedPackageId))
      : undefined;

  const shownPackage = modalItem ?? linkedPackage;

  const hasLinkedPackage = !!linkedPackage;
  useEffect(() => {
    if (hasLinkedPackage) {
      const modal = modalRef.current;
      // The tab panel is still hidden in this commit, and a hidden dialog cannot take focus
      const frame = requestAnimationFrame(() => modal?.showModal());
      // Browser back removes the linked package without closing the dialog
      return () => {
        cancelAnimationFrame(frame);
        modal?.close();
      };
    }
  }, [hasLinkedPackage]);

  return (
    <RestoreFocusProvider restoreFocus={restoreFocus}>
      <RestoreFocusFallback>
        <AccessPackageList
          isLoading={isLoading}
          showPackagesCount
          showAllPackages
          showAllAreas={isSearching}
          showUnassignedAvailableAreas={isSearching}
          minimizeAvailablePackages={!isSearching}
          searchString={searchString}
          serviceOwners={serviceOwners}
          onSelect={(accessPackage) => {
            setModalItem(accessPackage);
            modalRef.current?.showModal();
          }}
          availableActions={availableActions}
          onDelegateError={(accessPackage, error) => {
            setActionError(error);
            setModalItem(accessPackage);
            modalRef.current?.showModal();
          }}
          onRevokeError={(accessPackage, error) => {
            setActionError(error);
            setModalItem(accessPackage);
            modalRef.current?.showModal();
          }}
          noPackagesText={t('access_packages.user_has_no_packages')}
          filterByType={false}
        />
      </RestoreFocusFallback>
      <EditModal
        ref={modalRef}
        ariaLabel={t('delegation_modal.aria_label.access_package')}
        onClose={() => {
          if (shownPackage) {
            restoreFocus.requestFocus(shownPackage.id);
          }
          setModalItem(undefined);
          if (linkedPackageId) {
            void navigate(location, { replace: true, state: null });
          }
        }}
      >
        {shownPackage && (
          <AccessPackageInfo
            accessPackage={shownPackage}
            availableActions={availableActions}
          />
        )}
      </EditModal>
    </RestoreFocusProvider>
  );
};

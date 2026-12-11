import { Button, DsParagraph, useSnackbar } from '@altinn/altinn-components';
import * as React from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router';
import { TrashIcon } from '@navikt/aksel-icons';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import { amUIPath } from '@/routes/paths';
import type { ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';
import {
  useGetMaskinportenSupplierResourcesQuery,
  useRemoveMaskinportenSupplierMutation,
  useRemoveMaskinportenSupplierResourceMutation,
} from '@/rtk/features/maskinportenApi';

import { DelegationAction, EditModal } from '../common/DelegationModal/EditModal';
import { useDelegationModalContext } from '../common/DelegationModal/DelegationModalContext';
import { ConfirmDialog } from '../common/ConfirmDialog/ConfirmDialog';
import { PageContainer } from '../common/PageContainer/PageContainer';
import { UserPageHeader } from '../common/UserPageHeader/UserPageHeader';
import { usePartyRepresentation } from '../common/PartyRepresentationContext/PartyRepresentationContext';
import {
  RestoreFocusFallback,
  RestoreFocusProvider,
  useRestoreFocus,
  useRestoreFocusContext,
  useRestoreFocusOnDataChange,
} from '../common/RestoreFocus';

import { ScopeInfo } from './ScopeInfo';
import { ScopeDelegationModal } from './ScopeDelegationModal';
import { useMaskinportenResourceActions } from './hooks/useMaskinportenResourceActions';
import {
  DelegatedResourcesSection,
  MASKINPORTEN_RESOURCES_HEADING_ID,
} from './DelegatedResourcesSection';

const SupplierPageContentInner = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { openSnackbar } = useSnackbar();

  const [removeSupplier, { isLoading: isRemovingSupplier }] =
    useRemoveMaskinportenSupplierMutation();
  const [removeSupplierResource] = useRemoveMaskinportenSupplierResourceMutation();

  const { toParty, actingParty } = usePartyRepresentation();
  const party = actingParty?.id;
  const supplier = toParty?.organizationIdentifier ?? undefined;
  const supplierName = toParty?.name ? formatEntityDisplayName(toParty) : '';

  const [isDeleteDialogOpen, setIsDeleteDialogOpen] = React.useState(false);
  const scopeModalRef = React.useRef<HTMLDialogElement>(null);
  const [selectedResource, setSelectedResource] = React.useState<ServiceResource | null>(null);
  const { setActionError } = useDelegationModalContext();

  // `error` is set when giving a scope from its row failed: actionError is then already set and
  // ScopeInfo shows it.
  const openScope = (resource: ServiceResource, error = false) => {
    if (!error) {
      setActionError(null);
    }
    setSelectedResource(resource);
    scopeModalRef.current?.showModal();
  };

  const backUrl = `/${amUIPath.Maskinporten}#suppliers`;

  const {
    data: resourcePermissions,
    error: resourcesError,
    isFetching,
  } = useGetMaskinportenSupplierResourcesQuery({ party, supplier }, { skip: !party || !supplier });

  // Removing a resource refetches the list and drops the row; restore focus once that lands. The
  // edit modal restores synchronously on close. Both fall back to the section heading if the row is
  // gone (e.g. revoked from inside the modal).
  const requestFocusOnDataChange = useRestoreFocusOnDataChange(resourcePermissions);
  const restoreFocusContext = useRestoreFocusContext();

  const { remove, isLoading } = useMaskinportenResourceActions({
    remove: (resource) =>
      removeSupplierResource({
        party: party!,
        supplier: supplier!,
        resource: resource.identifier,
      }).unwrap(),
  });

  const handleRemove = (resource: ServiceResource) =>
    remove(resource, {
      onSuccess: (r) => {
        requestFocusOnDataChange(r.identifier, MASKINPORTEN_RESOURCES_HEADING_ID);
        openSnackbar({
          message: t('single_rights.delete_singleRight_success_message', {
            name: supplierName,
            resourceTitle: r.title,
          }),
          color: 'success',
        });
      },
      onError: (r) =>
        openSnackbar({
          message: t('single_rights.delete_singleRight_error_message', {
            name: supplierName,
            resourceTitle: r.title,
          }),
          color: 'danger',
        }),
    });

  const handleConfirmDeleteSupplier = async () => {
    if (!party || !supplier) return;
    try {
      await removeSupplier({ party, supplier, cascade: true }).unwrap();
      setIsDeleteDialogOpen(false);
      openSnackbar({
        message: t('maskinporten_page.remove_supplier_success', { name: supplierName }),
        color: 'success',
      });
      navigate(backUrl);
    } catch {
      openSnackbar({
        message: t('maskinporten_page.remove_supplier_error', { name: supplierName }),
        color: 'danger',
      });
    }
  };

  return (
    <PageContainer
      backUrl={backUrl}
      contentActions={[
        <Button
          key='delete'
          size='sm'
          variant='tertiary'
          onClick={() => setIsDeleteDialogOpen(true)}
        >
          <TrashIcon aria-hidden='true' />
          {t('maskinporten_page.remove_supplier_confirm')}
        </Button>,
      ]}
    >
      <UserPageHeader
        direction='to'
        displayRoles={false}
      />
      <RestoreFocusFallback>
        <DelegatedResourcesSection
          resourcePermissions={resourcePermissions}
          isFetching={isFetching}
          hasError={!!resourcesError}
          onRemove={handleRemove}
          isResourceLoading={isLoading}
          onResourceClick={(r) => {
            setSelectedResource(r);
            scopeModalRef.current?.showModal();
          }}
          otherScopes={{
            onSelect: openScope,
            // A given scope moves to the delegated list; focus its row there.
            onGiven: (r) =>
              requestFocusOnDataChange(r.identifier, MASKINPORTEN_RESOURCES_HEADING_ID),
          }}
          editModal={
            <EditModal
              ref={scopeModalRef}
              ariaLabel={t('delegation_modal.aria_label.maskinporten')}
              onClose={() => {
                // Restore focus to the row that opened the modal before clearing state. If the
                // resource was revoked inside the modal its row is gone, so the heading catches it.
                if (selectedResource) {
                  restoreFocusContext?.requestFocus(
                    selectedResource.identifier,
                    MASKINPORTEN_RESOURCES_HEADING_ID,
                  );
                }
                setSelectedResource(null);
              }}
            >
              {selectedResource && (
                <ScopeInfo
                  resource={selectedResource}
                  availableActions={[DelegationAction.DELEGATE, DelegationAction.REVOKE]}
                />
              )}
            </EditModal>
          }
          addNewResourceButton={
            <ScopeDelegationModal
              availableActions={[DelegationAction.DELEGATE, DelegationAction.REVOKE]}
            />
          }
        />
      </RestoreFocusFallback>
      <ConfirmDialog
        open={isDeleteDialogOpen}
        onCancel={() => setIsDeleteDialogOpen(false)}
        heading={t('maskinporten_page.remove_supplier_heading')}
        confirmLabel={t('maskinporten_page.remove_supplier_confirm')}
        onConfirm={handleConfirmDeleteSupplier}
        isLoading={isRemovingSupplier}
      >
        <DsParagraph>
          {t('maskinporten_page.remove_supplier_body', { name: supplierName })}
        </DsParagraph>
      </ConfirmDialog>
    </PageContainer>
  );
};

export const SupplierPageContent = () => {
  const restoreFocus = useRestoreFocus();
  return (
    <RestoreFocusProvider restoreFocus={restoreFocus}>
      <SupplierPageContentInner />
    </RestoreFocusProvider>
  );
};

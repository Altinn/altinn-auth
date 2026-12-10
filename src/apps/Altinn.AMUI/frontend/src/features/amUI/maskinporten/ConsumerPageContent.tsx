import { Button, DsParagraph, useSnackbar } from '@altinn/altinn-components';
import * as React from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router';
import { TrashIcon } from '@navikt/aksel-icons';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import { amUIPath } from '@/routes/paths';
import type { ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';
import {
  useGetMaskinportenConsumerResourcesQuery,
  useRemoveMaskinportenConsumerMutation,
  useRemoveMaskinportenConsumerResourceMutation,
} from '@/rtk/features/maskinportenApi';

import { DelegationAction, EditModal } from '../common/DelegationModal/EditModal';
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
import { useMaskinportenResourceActions } from './hooks/useMaskinportenResourceActions';
import {
  DelegatedResourcesSection,
  MASKINPORTEN_RESOURCES_HEADING_ID,
} from './DelegatedResourcesSection';

const backUrl = `/${amUIPath.Maskinporten}#consumers`;

const ConsumerPageContentInner = () => {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { openSnackbar } = useSnackbar();
  const { fromParty, actingParty } = usePartyRepresentation();
  const [isDeleteDialogOpen, setIsDeleteDialogOpen] = React.useState(false);
  const scopeModalRef = React.useRef<HTMLDialogElement>(null);
  const [selectedResource, setSelectedResource] = React.useState<ServiceResource | null>(null);
  const [removeConsumer, { isLoading: isRemovingConsumer }] =
    useRemoveMaskinportenConsumerMutation();
  const [removeConsumerResource] = useRemoveMaskinportenConsumerResourceMutation();
  const consumerOrgNumber = fromParty?.organizationIdentifier ?? undefined;
  const actingPartyUuid = actingParty?.id;
  const { remove, isLoading } = useMaskinportenResourceActions({
    remove: (resource) =>
      removeConsumerResource({
        party: actingPartyUuid!,
        consumer: consumerOrgNumber!,
        resource: resource.identifier,
      }).unwrap(),
  });
  const consumerName = fromParty?.name ? formatEntityDisplayName(fromParty) : '';
  const {
    data: resourcePermissions,
    error: resourcesError,
    isFetching,
  } = useGetMaskinportenConsumerResourcesQuery(
    { party: actingPartyUuid, consumer: consumerOrgNumber },
    { skip: !actingPartyUuid || !consumerOrgNumber },
  );

  // Removing a resource refetches the list and drops the row; restore focus once that lands. The
  // edit modal restores synchronously on close. Both fall back to the section heading if the row is
  // gone (e.g. revoked from inside the modal).
  const requestFocusOnDataChange = useRestoreFocusOnDataChange(resourcePermissions);
  const restoreFocusContext = useRestoreFocusContext();

  const handleRemove = (resource: ServiceResource) =>
    remove(resource, {
      onSuccess: (r) => {
        requestFocusOnDataChange(r.identifier, MASKINPORTEN_RESOURCES_HEADING_ID);
        openSnackbar({
          message: t('single_rights.delete_singleRight_success_message', {
            name: consumerName,
            resourceTitle: r.title,
          }),
          color: 'success',
        });
      },
      onError: (r) =>
        openSnackbar({
          message: t('single_rights.delete_singleRight_error_message', {
            name: consumerName,
            resourceTitle: r.title,
          }),
          color: 'danger',
        }),
    });

  const handleConfirmDeleteConsumer = async () => {
    if (!actingPartyUuid || !consumerOrgNumber) return;
    try {
      await removeConsumer({
        party: actingPartyUuid,
        consumer: consumerOrgNumber,
        cascade: true,
      }).unwrap();
      setIsDeleteDialogOpen(false);
      openSnackbar({
        message: t('maskinporten_page.remove_consumer_success', { name: consumerName }),
        color: 'success',
      });
      navigate(backUrl);
    } catch {
      openSnackbar({
        message: t('maskinporten_page.remove_consumer_error', { name: consumerName }),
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
          {t('maskinporten_page.remove_consumer_confirm')}
        </Button>,
      ]}
    >
      <UserPageHeader
        direction='from'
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
                  availableActions={[DelegationAction.REVOKE]}
                />
              )}
            </EditModal>
          }
        />
      </RestoreFocusFallback>
      <ConfirmDialog
        open={isDeleteDialogOpen}
        onCancel={() => setIsDeleteDialogOpen(false)}
        heading={t('maskinporten_page.remove_consumer_heading')}
        confirmLabel={t('maskinporten_page.remove_consumer_confirm')}
        onConfirm={handleConfirmDeleteConsumer}
        isLoading={isRemovingConsumer}
      >
        <DsParagraph>
          {t('maskinporten_page.remove_consumer_body', { name: consumerName })}
        </DsParagraph>
      </ConfirmDialog>
    </PageContainer>
  );
};

export const ConsumerPageContent = () => {
  const restoreFocus = useRestoreFocus();
  return (
    <RestoreFocusProvider restoreFocus={restoreFocus}>
      <ConsumerPageContentInner />
    </RestoreFocusProvider>
  );
};

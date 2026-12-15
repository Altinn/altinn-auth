import React, { useCallback, useId, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { DsAlert, DsParagraph, DsSkeleton, Switch } from '@altinn/altinn-components';
import { useParams } from 'react-router';
import { skipToken } from '@reduxjs/toolkit/query';

import { formatEntityDisplayName, isRightsLocked } from '@/resources/utils/reporteeUtils';
import type { Client } from '@/rtk/features/clientApi';
import {
  useAddAgentAccessPackagesMutation,
  useAddAgentResourcesMutation,
  useRemoveAgentAccessPackagesMutation,
  useRemoveAgentResourcesMutation,
  useGetAgentAccessPackagesQuery,
  useGetAgentResourcesQuery,
  useGetClientsQuery,
} from '@/rtk/features/clientApi';
import { useGetIsClientAdminQuery } from '@/rtk/features/userInfoApi';
import { amUIPath } from '@/routes/paths';
import { useBackUrl } from '@/resources/hooks';
import { PartyType } from '@/dataObjects/dtos/Party';

import { PageContainer } from '../common/PageContainer/PageContainer';
import { usePartyRepresentation } from '../common/PartyRepresentationContext/PartyRepresentationContext';
import { Breadcrumbs } from '../common/Breadcrumbs/Breadcrumbs';
import {
  createErrorDetails,
  TechnicalErrorParagraphs,
} from '../common/TechnicalErrorParagraphs/TechnicalErrorParagraphs';
import { UserPageHeader } from '../common/UserPageHeader/UserPageHeader';
import { UserPageHeaderSkeleton } from '../common/UserPageHeader/UserPageHeaderSkeleton';
import { ClientAdminSearchField } from '../common/ClientAdminSearchField/ClientAdminSearchField';
import { CollapsibleContainer } from '../common/CollapsibleContainer/CollapsibleContainer';
import { SearchHitsStatus } from '../common/SearchHitsStatus/SearchHitsStatus';
import { filterDeletedParties } from '../common/deletedPartyUtils';
import {
  RestoreFocusFallback,
  RestoreFocusProvider,
  useRestoreFocus,
} from '../common/RestoreFocus';
import { ClientBulkActions } from '../common/ClientBulkDelegation/ClientBulkActions';
import { useClientBulkDelegation } from '../common/ClientBulkDelegation/useClientBulkDelegation';
import { indexHeldAccess } from '../common/ClientBulkDelegation/getClientBulkItems';

import { AgentDetailsDeleteModal } from './AgentDetailsDeleteModal';
import { useAgentDetailsAccessClientLists } from './useAgentDetailsAccessClientLists';
import { AgentDetailsClientsList } from './AgentDetailsClientsList';
import classes from './AgentDetails.module.css';

export const AgentDetails = () => {
  const { t } = useTranslation();
  const { id } = useParams();
  const { toParty, actingParty } = usePartyRepresentation();
  const { data: isClientAdmin, isLoading: isLoadingIsClientAdmin } = useGetIsClientAdminQuery();
  const {
    data: agentAccessPackages,
    isLoading: isLoadingAgentAccessPackages,
    isFetching: isFetchingAgentAccessPackages,
    error: agentAccessPackagesError,
  } = useGetAgentAccessPackagesQuery(id ? { to: id } : skipToken);
  const {
    data: agentResources,
    isLoading: isLoadingAgentResources,
    isFetching: isFetchingAgentResources,
    error: agentResourcesError,
  } = useGetAgentResourcesQuery(id ? { to: id } : skipToken);
  const { data: clients, isLoading: isLoadingClients, error: clientsError } = useGetClientsQuery();
  const [showDeleted, setShowDeleted] = useState(false);
  const visibleClients = useMemo(
    () => (showDeleted ? clients : filterDeletedParties(clients, (client) => client.client)),
    [clients, showDeleted],
  );

  const [addAgentAccessPackages, { isLoading: isAddingAgentAccessPackages }] =
    useAddAgentAccessPackagesMutation();
  const [removeAgentAccessPackages, { isLoading: isRemovingAgentAccessPackages }] =
    useRemoveAgentAccessPackagesMutation();
  const [addAgentResources, { isLoading: isAddingAgentResources }] = useAddAgentResourcesMutation();
  const [removeAgentResources, { isLoading: isRemovingAgentResources }] =
    useRemoveAgentResourcesMutation();
  const [searchString, setSearchString] = useState<string>('');
  const { clientsWithAgentAccess, clientsWithoutAgentAccess, searchHits } =
    useAgentDetailsAccessClientLists({
      agentAccessPackages,
      agentResources,
      clients: visibleClients,
      searchString,
    });
  const [expandedIds, setExpandedIds] = useState<string[]>([]);
  const toggleExpanded = (id: string) =>
    setExpandedIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  React.useEffect(() => {
    setExpandedIds([]);
  }, [id]);

  const backUrl = useBackUrl(`/${amUIPath.ClientAdministration}#users`);
  const userName = formatEntityDisplayName(toParty);
  const toPartyUuid = toParty?.id;
  const actingPartyUuid = actingParty?.id;
  const accessStateClients = agentAccessPackages ?? [];
  const resourceAccessClients = agentResources ?? [];
  const actionsDisabled =
    isAddingAgentAccessPackages ||
    isRemovingAgentAccessPackages ||
    isAddingAgentResources ||
    isRemovingAgentResources ||
    isFetchingAgentAccessPackages ||
    isFetchingAgentResources ||
    !toPartyUuid ||
    !actingPartyUuid;
  const assignedSectionId = useId();
  const unassignedSectionId = useId();
  // One zone for both sections, so a client that moves between them is still found by its id.
  const restoreFocus = useRestoreFocus();
  const heldPackages = useMemo(
    () => indexHeldAccess(agentAccessPackages ?? [], (held) => held.client.id),
    [agentAccessPackages],
  );
  const heldResources = useMemo(
    () => indexHeldAccess(agentResources ?? [], (held) => held.client.id),
    [agentResources],
  );
  const bulk = useClientBulkDelegation({
    actingPartyUuid,
    heldPackages,
    heldResources,
    disabled: actionsDisabled,
    addAgentAccessPackages,
    removeAgentAccessPackages,
    addAgentResources,
    removeAgentResources,
  });
  const renderClientActions = useCallback(
    (client: Client, restoreFocusFallbackId?: string) => {
      const clientId = client.client.id;
      const items = bulk.getItems(client.access, clientId);
      if (items.missing.length === 0 && items.held.length === 0) return null;
      return (
        <ClientBulkActions
          rowKey={clientId}
          rowKind='client'
          restoreFocusFallbackId={restoreFocusFallbackId}
          target={{ clientId, agentId: toPartyUuid }}
          names={{ clientName: formatEntityDisplayName(client.client), agentName: userName }}
          items={items}
          bulk={bulk}
        />
      );
    },
    [bulk, toPartyUuid, userName],
  );

  if (isClientAdmin === false) {
    return (
      <DsAlert data-color='warning'>{t('client_administration_page.no_access_title')}</DsAlert>
    );
  }

  if (agentAccessPackagesError || agentResourcesError || clientsError) {
    const delegationsErrorDetails = createErrorDetails(
      agentAccessPackagesError ?? agentResourcesError,
    );
    const clientsErrorDetails = createErrorDetails(clientsError);
    return (
      <>
        {!!delegationsErrorDetails && (
          <DsAlert data-color='danger'>
            <DsParagraph>{t('client_administration_page.load_delegations_error')}</DsParagraph>
            <TechnicalErrorParagraphs
              status={delegationsErrorDetails.status}
              time={delegationsErrorDetails.time}
              traceId={delegationsErrorDetails.traceId}
            />
          </DsAlert>
        )}
        {!!clientsErrorDetails && (
          <DsAlert data-color='danger'>
            <DsParagraph>{t('client_administration_page.error_loading_clients')}</DsParagraph>
            <TechnicalErrorParagraphs
              status={clientsErrorDetails.status}
              time={clientsErrorDetails.time}
              traceId={clientsErrorDetails.traceId}
            />
          </DsAlert>
        )}
      </>
    );
  }

  return (
    <>
      <Breadcrumbs
        items={['root', 'client_administration']}
        lastBreadcrumb={{
          label: userName,
        }}
      />
      <PageContainer
        backUrl={backUrl}
        contentActions={
          <AgentDetailsDeleteModal
            agentId={id}
            backUrl={backUrl}
          />
        }
      >
        {isLoadingIsClientAdmin ||
        isLoadingAgentAccessPackages ||
        isLoadingAgentResources ||
        isLoadingClients ? (
          <>
            <UserPageHeaderSkeleton />
            <DsSkeleton
              width='100%'
              height='200px'
              variant='rectangle'
              style={{ marginTop: '1.5rem' }}
            />
          </>
        ) : (
          <>
            <UserPageHeader
              direction='to'
              displayDirection={false}
              displayRoles={false}
            />
            {toParty?.type === PartyType.SystemUser && isRightsLocked(toParty) ? (
              <div>TODO: låst systembruker skal ha rettighetssett</div>
            ) : (
              <RestoreFocusProvider restoreFocus={restoreFocus}>
                <RestoreFocusFallback>
                  <ClientAdminSearchField
                    setSearchString={setSearchString}
                    searchPlaceholder={t('my_clients_page.search_placeholder')}
                    filters={
                      <Switch
                        onChange={(e) => setShowDeleted(e.target.checked)}
                        checked={showDeleted}
                        label={t('common.show_deleted')}
                      />
                    }
                  />
                  <SearchHitsStatus
                    hits={searchHits}
                    searchString={searchString}
                  />
                  <div className={classes.clientSections}>
                    <section aria-labelledby={assignedSectionId}>
                      <CollapsibleContainer
                        heading={t('client_administration_page.agent_has_clients_tab')}
                        searchString={searchString}
                        id={assignedSectionId}
                        defaultOpen
                      >
                        <AgentDetailsClientsList
                          clients={clientsWithAgentAccess}
                          agentAccessPackages={accessStateClients}
                          agentResources={resourceAccessClients}
                          isLoading={bulk.disabled || bulk.hasActiveRun}
                          renderClientActions={renderClientActions}
                          toPartyUuid={toPartyUuid}
                          actingPartyUuid={actingPartyUuid}
                          addAgentAccessPackages={addAgentAccessPackages}
                          removeAgentAccessPackages={removeAgentAccessPackages}
                          addAgentResources={addAgentResources}
                          removeAgentResources={removeAgentResources}
                          searchString={searchString}
                          emptyText={t('client_administration_page.no_delegations')}
                          expandedIds={expandedIds}
                          onToggleExpanded={toggleExpanded}
                          restoreFocusFallbackId={assignedSectionId}
                        />
                      </CollapsibleContainer>
                    </section>
                    <section aria-labelledby={unassignedSectionId}>
                      <CollapsibleContainer
                        heading={t('client_administration_page.agent_can_get_clients_tab')}
                        searchString={searchString}
                        id={unassignedSectionId}
                      >
                        <AgentDetailsClientsList
                          clients={clientsWithoutAgentAccess}
                          agentAccessPackages={accessStateClients}
                          agentResources={resourceAccessClients}
                          toPartyUuid={toPartyUuid}
                          actingPartyUuid={actingPartyUuid}
                          isLoading={bulk.disabled || bulk.hasActiveRun}
                          renderClientActions={renderClientActions}
                          addAgentAccessPackages={addAgentAccessPackages}
                          removeAgentAccessPackages={removeAgentAccessPackages}
                          addAgentResources={addAgentResources}
                          removeAgentResources={removeAgentResources}
                          searchString={searchString}
                          emptyText={t('client_administration_page.no_clients')}
                          expandedIds={expandedIds}
                          onToggleExpanded={toggleExpanded}
                          restoreFocusFallbackId={unassignedSectionId}
                        />
                      </CollapsibleContainer>
                    </section>
                  </div>
                </RestoreFocusFallback>
              </RestoreFocusProvider>
            )}
          </>
        )}
      </PageContainer>
    </>
  );
};

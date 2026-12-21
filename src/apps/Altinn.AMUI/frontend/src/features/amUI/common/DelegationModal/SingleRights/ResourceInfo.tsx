import * as React from 'react';
import { DsAlert, DsButton, DsHeading, DsParagraph } from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import type { ActionError } from '@/resources/hooks/useActionError';
import { useIsMobileOrSmaller } from '@/resources/utils/screensizeUtils';
import { StatusMessageForScreenReader } from '@/components/StatusMessageForScreenReader/StatusMessageForScreenReader';
import { useRevokeResource } from '@/resources/hooks/useRevokeResource';
import { useUpdateResource } from '@/resources/hooks/useUpdateResource';
import { useDelegateRights } from '@/resources/hooks/useDelegateRights';
import {
  useGetSingleRightsForRightholderQuery,
  type ServiceResource,
} from '@/rtk/features/singleRights/singleRightsApi';

import { createErrorDetails } from '../../TechnicalErrorParagraphs/TechnicalErrorParagraphs';
import { StatusSection } from '../../StatusSection/StatusSection';
import { LoadingAnimation } from '../../LoadingAnimation/LoadingAnimation';
import { useInheritedStatusInfo } from '../../useInheritedStatus';
import { usePartyRepresentation } from '../../PartyRepresentationContext/PartyRepresentationContext';
import { getMissingAccessMessage } from '../missingAccessUtils';
import { useRightsSection } from '../utils/useRightsSection';
import {
  getApprovalSelection,
  type ApprovalSelection,
  type HandledRights,
} from '../utils/rightsUtils';
import { DelegationAction } from '../EditModal';
import { LastModifiedInfo } from '../LastModifiedInfo';
import { isExpiredResource } from '../../ResourceList/utils';
import { focusFirstEnabledButton, useRestoreFocusAfterSettled } from '../../RestoreFocus';
import { useCanRedelegateResource, useRevokeConfirmation } from '../../RevokeConfirmation';
import { ResourcePackages } from '../../ResourcePackages/ResourcePackages';

import { ResourceHeading } from './ResourceHeading';
import { ResourceInfoSkeleton } from './ResourceInfoSkeleton';
import { ResourceAlert } from './ResourceAlert';
import { RightsSection } from './RightsSection';
import { useSingleRightsDelegationRightsData } from './hooks/useSingleRightsDelegationRightsData';
import { useSingleRightRequests } from './hooks/useSingleRightRequests';
import classes from './ResourceInfo.module.css';

export interface ResourceInfoProps {
  resource: ServiceResource;
  onDelegate?: () => void;
  availableActions?: DelegationAction[];
  // Optional for the single right request flow, where there may not be a toParty in context
  toPartyName?: string;
  /** An action taken outside the dialog (e.g. from a list) that failed; shown in the resource alert. */
  actionError?: ActionError | null;
  packageLink?: 'packagesTab' | 'poaOverview';
  /** For a request that is already handled: the rights that were given or asked for. */
  handledRights?: HandledRights;
  /** For a request to approve: the rights asked for. Empty, null or left out means the whole service. */
  requestedRightKeys?: string[] | null;
  /**
   * For a request to approve: lets the approver choose which rights to give, and is told what is
   * chosen. Must keep its identity between renders.
   */
  onApprovalSelectionChange?: (selection: ApprovalSelection) => void;
}

export const ResourceInfo = ({
  resource,
  onDelegate,
  availableActions,
  toPartyName,
  actionError,
  packageLink,
  handledRights,
  requestedRightKeys,
  onApprovalSelectionChange,
}: ResourceInfoProps) => {
  const isSmall = useIsMobileOrSmaller();
  const { t } = useTranslation();
  // The provider renders its children while it is still resolving the parties. Until then toParty is
  // undefined, so every query below is skipped and reports not-loading; without this the content
  // would flash with empty data before the skeleton appears.
  const {
    actingParty,
    fromParty,
    toParty,
    isLoading: isPartyRepresentationLoading,
  } = usePartyRepresentation();

  const isSingleRightRequest = availableActions?.includes(DelegationAction.REQUEST);
  const hasDelegateAction = availableActions?.includes(DelegationAction.DELEGATE);
  const isApproveView = availableActions?.includes(DelegationAction.APPROVE);
  // A request that is already handled has nothing left to approve
  const hasApproveAction = isApproveView && !handledRights;
  const hasRevokeAction = availableActions?.includes(DelegationAction.REVOKE);
  const canChooseRights =
    isSingleRightRequest && window.featureFlags?.enableRequestRightKeys === true;
  const canAdjustApproval = !!hasApproveAction && !!onApprovalSelectionChange;
  const requestToApprove = React.useMemo(
    () => (canAdjustApproval ? { requestedRightKeys } : undefined),
    [canAdjustApproval, requestedRightKeys],
  );

  const { data: resourceDelegations, isLoading: isResourceDelegationsLoading } =
    useGetSingleRightsForRightholderQuery(
      {
        actingParty: actingParty?.id || '',
        from: fromParty?.id || '',
        to: toParty?.id || '',
      },
      { skip: !actingParty || !fromParty || !toParty },
    );

  const {
    createRequest,
    updateRequest,
    deleteRequest,
    hasPendingRequest,
    getPendingRequest,
    isLoadingRequest,
    isUpdatingRequest,
    isLoadingRequests,
  } = useSingleRightRequests({
    canRequestRights: isSingleRightRequest,
    actingPartyUuid: actingParty?.id,
    fromPartyUuid: fromParty?.id,
  });
  const pendingRequest = canChooseRights ? getPendingRequest(resource.identifier) : undefined;

  const {
    rights,
    setRights,
    hasAccess,
    isLoading: isRightsSectionLoading,
    isDelegationCheckLoading,
    isDelegationCheckError,
    delegationCheckError,
    delegationCheckedActions,
    rightsMetaTechnicalErrorDetails,
  } = useSingleRightsDelegationRightsData({
    resource,
    isRequest: isSingleRightRequest,
    pendingRequest: pendingRequest ?? requestToApprove,
    handledRights,
  });

  React.useEffect(() => {
    // Nothing is reported until the rights are known, so that an empty list is not read as a choice.
    // That also holds when the lookup of what the approver can give failed: no right can be chosen
    // then, and the request can still be approved as it was asked for
    if (canAdjustApproval && rights.length > 0 && delegationCheckedActions) {
      onApprovalSelectionChange?.(getApprovalSelection(rights, requestedRightKeys));
    }
  }, [
    canAdjustApproval,
    onApprovalSelectionChange,
    rights,
    requestedRightKeys,
    delegationCheckedActions,
  ]);

  const newRightKeys = rights.filter((r) => r.checked && !r.delegated).map((r) => r.rightKey);
  const givenRightKeys = rights.filter((r) => r.delegated).map((r) => r.rightKey);
  const pendingRightKeys = (
    pendingRequest?.requestedRightKeys?.length
      ? pendingRequest.requestedRightKeys
      : rights.map((r) => r.rightKey)
  ).filter((key) => !givenRightKeys.includes(key));
  const hasRequestChanges =
    newRightKeys.length !== pendingRightKeys.length ||
    newRightKeys.some((key) => !pendingRightKeys.includes(key));

  const delegateRights = useDelegateRights();
  const updateResource = useUpdateResource();
  const revokeRight = useRevokeResource();

  const {
    delegateChosenRights,
    saveEditedRights,
    revokeResource,
    hasUnsavedChanges,
    undelegableActions,
    delegationError,
    isActionLoading,
    isActionSuccess,
  } = useRightsSection({
    rights,
    onDelegate,
    actions: {
      delegate: (actionKeys, onSuccess, onError) =>
        delegateRights(actionKeys, resource.identifier, onSuccess, onError),
      update: (actionKeys, onSuccess, onError) =>
        updateResource(resource.identifier, actionKeys, onSuccess, onError),
      revoke: (onSuccess, onError) => revokeRight(resource.identifier, onSuccess, onError),
    },
  });

  const rawMissingAccess = delegationCheckedActions
    ? getMissingAccessMessage(
        delegationCheckedActions,
        t,
        resource?.resourceOwnerName,
        actingParty?.name,
      )
    : null;
  const missingAccess = isActionLoading || delegationError ? null : rawMissingAccess;

  const delegationCheckErrorDetails = isDelegationCheckError
    ? createErrorDetails(delegationCheckError)
    : null;
  // A failed delegation from outside the dialog is reported like a failed lookup: in ResourceAlert.
  const actionErrorDetails = actionError
    ? {
        status: actionError.httpStatus,
        time: actionError.timestamp,
        traceId: actionError.details?.traceId,
      }
    : null;
  const technicalErrorDetails =
    rightsMetaTechnicalErrorDetails ?? delegationCheckErrorDetails ?? actionErrorDetails;

  const resourcePermissions =
    resourceDelegations?.find((d) => d.resource.identifier === resource.identifier)?.permissions ||
    [];

  const inheritedStatus = useInheritedStatusInfo({
    permissions: resourcePermissions,
    toParty,
    fromParty,
    actingParty,
  });

  const toName = toPartyName ?? formatEntityDisplayName(toParty);

  // When approving, the rights the one who asks already has do not make up for rights the approver
  // cannot give, so they do not hide the warnings as they do when editing given rights
  const hasAccessToEdit = hasAccess && !hasApproveAction;
  const hasDelegableRights = rights.some((r) => r.delegable);
  const showMissingRightsStatus =
    !hasAccessToEdit && rights.length > 0 && !hasDelegableRights && !isSingleRightRequest;
  const cannotDelegateHere = resource?.delegable === false && !isSingleRightRequest;
  const cannotRequestRight = resource?.delegable === false && isSingleRightRequest;

  // An approver who can choose rights can give the ones they have. The rights are then shown
  // together with a warning, where an approver who cannot choose only gets the warning
  const canApprovePartly = canAdjustApproval && hasDelegableRights;
  const asksForWholeService = !requestedRightKeys?.length;
  // Rights the one who asks already has are shown as given, not as something the approver lacks
  const rightsNotToGive = hasApproveAction
    ? rights.filter((r) => !r.delegable && !r.delegated)
    : [];
  const askedForNotToGive = rightsNotToGive.filter(
    (r) => asksForWholeService || requestedRightKeys?.includes(r.rightKey),
  );
  const cannotGiveAllAskedFor = canApprovePartly && askedForNotToGive.length > 0;
  const cannotApproveAllHeading = cannotGiveAllAskedFor
    ? t('delegation_modal.service_error.approve_partly_heading')
    : null;
  // The rights that are asked for but cannot be given are named apart from the rest, so it shows
  // what the one who asks will not get. For the whole service that is every one of them
  const notToGiveNames = hasApproveAction
    ? rightsNotToGive.filter((r) => !askedForNotToGive.includes(r)).map((r) => r.rightName)
    : undelegableActions;
  const askedForNotToGiveNames = askedForNotToGive.map((r) => r.rightName);

  const displayResourceAlert =
    (isSingleRightRequest && resource?.delegable === false) ||
    !!technicalErrorDetails ||
    (hasApproveAction && !canApprovePartly && missingAccess) ||
    ((hasDelegateAction || hasApproveAction) &&
      !hasAccessToEdit &&
      (isDelegationCheckError ||
        resource?.delegable === false ||
        (rights.length > 0 && !rights.some((r) => r.delegable === true))));

  const isLoadingSingleRightRequest = isLoadingRequest(resource.identifier);
  const isUpdatingSingleRightRequest = isUpdatingRequest(resource.identifier);

  const isExpired = isExpiredResource(resource);
  const isExpiredDescription = !isSingleRightRequest
    ? t('delegation_modal.expired_resource_description', { name: toName })
    : t('delegation_modal.expired_resource_request_description');

  const { canRedelegateResource } = useCanRedelegateResource();
  const { confirmRevoke, revokeConfirmationDialog } = useRevokeConfirmation();

  const confirmAndRevokeResource = () =>
    confirmRevoke(
      resource.identifier,
      () => canRedelegateResource(resource.identifier),
      revokeResource,
      { name: resource.title, toName },
    );

  const actionsRef = React.useRef<HTMLDivElement>(null);
  useRestoreFocusAfterSettled({
    isSettled:
      !isActionLoading &&
      !isActionSuccess &&
      !isPartyRepresentationLoading &&
      !isRightsSectionLoading &&
      !isResourceDelegationsLoading &&
      !isLoadingRequests &&
      !isLoadingSingleRightRequest,
    requestWhen: isActionLoading || isLoadingSingleRightRequest,
    onRestore: () => focusFirstEnabledButton(actionsRef.current),
  });

  return (
    <>
      <StatusMessageForScreenReader politenessSetting='assertive'>
        {delegationError ?? (canApprovePartly ? cannotApproveAllHeading : missingAccess) ?? ''}
      </StatusMessageForScreenReader>
      <div>
        <ResourceHeading
          resource={resource}
          level={2}
        />
        {isActionLoading || isActionSuccess ? (
          <LoadingAnimation
            isLoading={isActionLoading}
            displaySuccess={isActionSuccess}
          />
        ) : isPartyRepresentationLoading ||
          isRightsSectionLoading ||
          isResourceDelegationsLoading ||
          // Only fetched in the request flow; until it arrives the dialog can't tell whether to
          // offer "request" or "withdraw request".
          isLoadingRequests ? (
          <ResourceInfoSkeleton />
        ) : (
          <>
            {cannotApproveAllHeading && (
              <DsAlert
                data-color='warning'
                data-size='sm'
                className={classes.resourceAlert}
              >
                <DsHeading
                  level={3}
                  data-size='2xs'
                >
                  {cannotApproveAllHeading}
                </DsHeading>
                <DsParagraph>
                  {asksForWholeService
                    ? t('delegation_modal.service_error.approve_partly_whole_service')
                    : t('delegation_modal.service_error.approve_partly_adjusted')}
                </DsParagraph>
              </DsAlert>
            )}
            <div
              className={classes.resourceInfo}
              data-size={isSmall ? 'xs' : 'md'}
            >
              <StatusSection
                userHasAccess={hasAccess}
                showDelegationCheckWarning={showMissingRightsStatus}
                inheritedStatus={inheritedStatus}
                cannotDelegateHere={cannotDelegateHere}
                cannotRequestRight={cannotRequestRight}
                isPendingRequest={hasPendingRequest(resource.identifier)}
              />
              {resource.description && <DsParagraph>{resource.description}</DsParagraph>}
              {resource.rightDescription && <DsParagraph>{resource.rightDescription}</DsParagraph>}
              <ResourcePackages
                resourceIdentifier={resource.identifier}
                linkTo={packageLink}
              />
              {isExpired && <DsParagraph>{isExpiredDescription}</DsParagraph>}
            </div>
            {displayResourceAlert ? (
              <ResourceAlert
                error={technicalErrorDetails}
                availableActions={availableActions}
                rightReasons={rights.flatMap((r) => r.delegationReasons)}
                resource={resource}
                className={classes.resourceAlert}
              />
            ) : (
              <RightsSection
                rights={rights}
                setRights={setRights}
                undelegableActions={notToGiveNames}
                requestedUndelegableActions={askedForNotToGiveNames}
                isDelegationCheckLoading={isDelegationCheckLoading}
                toName={toName}
                availableActions={availableActions}
                delegationError={delegationError}
                missingAccess={missingAccess && hasDelegateAction ? missingAccess : null}
                hasAccessAndNoChanges={hasAccess && !hasUnsavedChanges}
                editable={hasDelegateAction || canChooseRights || canAdjustApproval}
                handledOutcome={handledRights?.outcome}
              />
            )}
            <div
              ref={actionsRef}
              className={classes.actions}
            >
              {hasPendingRequest(resource.identifier) && isSingleRightRequest && (
                <div className={classes.editButtons}>
                  {canChooseRights && (
                    <DsButton
                      data-size='sm'
                      disabled={
                        isLoadingSingleRightRequest ||
                        !hasRequestChanges ||
                        newRightKeys.length === 0
                      }
                      loading={isUpdatingSingleRightRequest}
                      onClick={() => updateRequest(resource, newRightKeys)}
                    >
                      {t('delegation_modal.request.update_request')}
                    </DsButton>
                  )}
                  <DsButton
                    data-size='sm'
                    variant='secondary'
                    disabled={isLoadingSingleRightRequest}
                    data-color='danger'
                    loading={isLoadingSingleRightRequest && !isUpdatingSingleRightRequest}
                    onClick={() => deleteRequest(resource)}
                  >
                    {t('delegation_modal.request.delete_request')}
                  </DsButton>
                </div>
              )}
              <div className={classes.editButtons}>
                {hasDelegateAction && (
                  <DsButton
                    data-size='sm'
                    disabled={
                      isActionLoading ||
                      !!displayResourceAlert ||
                      !rights.some((r) => r.checked === true) ||
                      !hasUnsavedChanges
                    }
                    onClick={hasAccess ? saveEditedRights : delegateChosenRights}
                  >
                    {hasAccess ? t('common.update_poa') : t('common.give_poa')}
                  </DsButton>
                )}
                {!hasPendingRequest(resource.identifier) &&
                  isSingleRightRequest &&
                  (!hasAccess || (canChooseRights && newRightKeys.length > 0)) && (
                    <DsButton
                      data-size='sm'
                      disabled={
                        !!displayResourceAlert ||
                        isLoadingSingleRightRequest ||
                        (canChooseRights && newRightKeys.length === 0)
                      }
                      loading={isLoadingSingleRightRequest}
                      onClick={() =>
                        createRequest(
                          resource,
                          // No right keys means the whole resource
                          canChooseRights && newRightKeys.length < rights.length
                            ? newRightKeys
                            : undefined,
                        )
                      }
                    >
                      {t('common.request_poa')}
                    </DsButton>
                  )}
                {hasAccess && toParty && hasRevokeAction && (
                  <DsButton
                    data-size='sm'
                    variant='secondary'
                    onClick={confirmAndRevokeResource}
                    disabled={
                      isActionLoading ||
                      rights.length === 0 ||
                      rights.some((r) => r.inherited === true)
                    }
                    data-color='danger'
                  >
                    {t('common.delete_poa')}
                  </DsButton>
                )}
                {hasAccess && !isApproveView && (
                  <LastModifiedInfo permissions={resourcePermissions} />
                )}
              </div>
            </div>
          </>
        )}
      </div>
      {revokeConfirmationDialog}
    </>
  );
};

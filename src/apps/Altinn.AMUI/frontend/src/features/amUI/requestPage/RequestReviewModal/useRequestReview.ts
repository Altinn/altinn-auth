import { useState, useEffect, useCallback } from 'react';
import { useSnackbar } from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';
import type { FetchBaseQueryError } from '@reduxjs/toolkit/query';

import { getActionError } from '@/resources/hooks/useActionError';
import {
  useApproveRequestMutation,
  useApproveRequestV2Mutation,
  useRejectRequestMutation,
  useGetEnrichedReceivedResourceRequestsQuery,
  useGetEnrichedReceivedResourceRequestsV2Query,
  type EnrichedResourceRequest,
  useGetEnrichedReceivedPackageRequestsQuery,
  type EnrichedPackageRequest,
} from '@/rtk/features/requestApi';
import {
  useLazyDelegationCheckQuery,
  type ServiceResource,
  type DelegationCheckedRight,
} from '@/rtk/features/singleRights/singleRightsApi';
import { type AccessPackage } from '@/rtk/features/accessPackageApi';

import { isApprovedStatus, type Request, type ProcessedStatus } from '../types';
import type { RequestErrorAlertProps } from '../RequestErrorAlert';
import { usePartyRepresentation } from '../../common/PartyRepresentationContext/PartyRepresentationContext';
import { useAccessPackageDelegationCheck } from '../../common/DelegationCheck/AccessPackageDelegationCheckContext';
import { createErrorDetails } from '../../common/TechnicalErrorParagraphs/TechnicalErrorParagraphs';
import type { HandledRights } from '../../common/DelegationModal/utils/rightsUtils';

/** Validation errors from approving that the approver can do something about, and the text for each */
const APPROVE_VALIDATION_MESSAGES: Record<string, string | undefined> = {
  'AM.VLD-00036': 'request_page.approve_failed_already_handled',
  'AM.VLD-00054': 'request_page.approve_failed_invalid_rights',
  'AM.VLD-00055': 'request_page.approve_failed_invalid_rights',
  'AM.VLD-00056': 'request_page.approve_failed_rights_not_yours',
};

type SnapshotRequests = {
  resourceRequests: EnrichedResourceRequest[];
  packageRequests: EnrichedPackageRequest[];
};

export type ProcessedRequest = {
  status: ProcessedStatus;
  handledAt: string;
  /** The rights that were given or asked for. Only set for a service when reading from version 2 */
  handledRights?: HandledRights;
};

export const useRequestReview = (request: Request | null, onClose: () => void) => {
  const { t } = useTranslation();
  const { actingParty } = usePartyRepresentation();
  const [approveRequest] = useApproveRequestMutation();
  const [approveRequestV2] = useApproveRequestV2Mutation();
  const [rejectRequest] = useRejectRequestMutation();
  const [lazyDelegationCheck] = useLazyDelegationCheckQuery();
  const { openSnackbar } = useSnackbar();

  // Version 2 of the request API says which rights are asked for, and lets the approver choose
  // which ones to give
  const canAdjustRights = window.featureFlags?.enableRequestRightKeys === true;
  const resourceRequestArgs = {
    party: actingParty?.id || '',
    from: request?.partyUuid || '',
    status: ['Pending' as const],
  };
  const skipResourceRequests = !actingParty?.id || !request?.partyUuid;
  const resourceRequestsV1 = useGetEnrichedReceivedResourceRequestsQuery(resourceRequestArgs, {
    skip: skipResourceRequests || canAdjustRights,
  });
  const resourceRequestsV2 = useGetEnrichedReceivedResourceRequestsV2Query(resourceRequestArgs, {
    skip: skipResourceRequests || !canAdjustRights,
  });
  const {
    data: resourceRequests,
    isLoading: isLoadingResourceRequests,
    isFetching: isFetchingResourceRequests,
    error: resourceRequestsError,
  } = canAdjustRights ? resourceRequestsV2 : resourceRequestsV1;
  const {
    data: packageRequests,
    isLoading: isLoadingPackageRequests,
    isFetching: isFetchingPackageRequests,
    error: packageRequestsError,
  } = useGetEnrichedReceivedPackageRequestsQuery(
    { party: actingParty?.id || '', from: request?.partyUuid || '', status: ['Pending'] },
    { skip: !actingParty?.id || !request?.partyUuid },
  );

  // Snapshot: capture first non-empty result, keep it stable while modal is open
  const [snapshotRequests, setSnapshotRequests] = useState<SnapshotRequests>({
    resourceRequests: [],
    packageRequests: [],
  });
  const [selectedResource, setSelectedResource] = useState<ServiceResource | null>(null);
  const [selectedPackage, setSelectedPackage] = useState<AccessPackage | null>(null);
  const [processedRequests, setProcessedRequests] = useState<Record<string, ProcessedRequest>>({});
  const [delegationChecks, setDelegationChecks] = useState<
    Record<string, DelegationCheckedRight[]>
  >({});
  const [actionLoading, setActionLoading] = useState<'approve' | 'reject' | null>(null);
  const [bulkActionLoading, setBulkActionLoading] = useState<'approveAll' | 'rejectAll' | null>(
    null,
  );
  const [actionError, setActionError] = useState<RequestErrorAlertProps | null>(null);
  const [resourceDelegationCheckError, setResourceDelegationCheckError] =
    useState<FetchBaseQueryError>();
  const { canDelegatePackage, error: packageDelegationCheckError } =
    useAccessPackageDelegationCheck();

  // Reset state only when switching to a different party (not on every object reference change)
  const requestPartyUuid = request?.partyUuid;
  useEffect(() => {
    setSnapshotRequests({ resourceRequests: [], packageRequests: [] });
    setSelectedResource(null);
    setSelectedPackage(null);
    setProcessedRequests({});
    setDelegationChecks({});
    setActionLoading(null);
    setBulkActionLoading(null);
    setActionError(null);
    setResourceDelegationCheckError(undefined);
  }, [requestPartyUuid]);

  useEffect(() => {
    if (
      !isFetchingResourceRequests &&
      !isFetchingPackageRequests &&
      resourceRequests &&
      packageRequests &&
      snapshotRequests.resourceRequests.length === 0 &&
      snapshotRequests.packageRequests.length === 0 &&
      (resourceRequests.length > 0 || packageRequests.length > 0)
    ) {
      setSnapshotRequests({ resourceRequests, packageRequests });
    }
  }, [
    resourceRequests,
    packageRequests,
    isFetchingResourceRequests,
    isFetchingPackageRequests,
    snapshotRequests.resourceRequests.length,
    snapshotRequests.packageRequests.length,
  ]);

  useEffect(() => {
    if (snapshotRequests.resourceRequests.length === 0) return;
    snapshotRequests.resourceRequests.forEach(async (req) => {
      const resourceId = req.resource.identifier;
      if (delegationChecks[resourceId]) return;
      try {
        const result = await lazyDelegationCheck({ resourceId }).unwrap();
        setDelegationChecks((prev) => ({ ...prev, [resourceId]: result }));
      } catch (error) {
        // If delegation check fails, treat as no data and show the error
        setResourceDelegationCheckError(error as FetchBaseQueryError);
      }
    });
    // Deliberately keyed on snapshotRequests alone: depending on delegationChecks would
    // re-run this effect on every result it writes. The guard above skips ids already checked.
  }, [snapshotRequests]); // eslint-disable-line react-hooks/exhaustive-deps

  /** Whether the approver lacks one or more of the rights of the service. False when not known */
  const lacksRights = useCallback(
    (resourceId: string) =>
      delegationChecks[resourceId]?.some((check) => check.result === false) ?? false,
    [delegationChecks],
  );

  const cannotApprove = useCallback(
    ({ resourceId, packageId }: { resourceId?: string; packageId?: string }) => {
      if (packageId) {
        const packageCheck = canDelegatePackage(packageId);
        if (packageCheck === undefined) return false; // allow if no data
        return !packageCheck.result;
      } else if (resourceId) {
        // An approver who can choose rights can give the ones they have, so only one who has none
        // of them is stopped
        if (canAdjustRights) {
          const checks = delegationChecks[resourceId];
          return !!checks?.length && checks.every((check) => check.result === false);
        }
        return lacksRights(resourceId);
      }
      return false;
    },
    [delegationChecks, canDelegatePackage, canAdjustRights, lacksRights],
  );

  /**
   * Whether a request must be opened to be approved: the approver can give some of the rights of
   * the service, but not all. «Godkjenn alle» leaves these, since it sends no choice of rights
   */
  const mustBeApprovedAlone = useCallback(
    ({ resourceId }: { resourceId?: string }) =>
      !!resourceId && lacksRights(resourceId) && !cannotApprove({ resourceId }),
    [lacksRights, cannotApprove],
  );

  const handleClose = () => {
    setSnapshotRequests({ resourceRequests: [], packageRequests: [] });
    setSelectedResource(null);
    setSelectedPackage(null);
    setProcessedRequests({});
    setDelegationChecks({});
    setActionLoading(null);
    setBulkActionLoading(null);
    setActionError(null);
    setResourceDelegationCheckError(undefined);
    onClose();
  };

  const showActionError = (heading: string, error: unknown) => {
    const { httpStatus, timestamp, details } = getActionError(error);
    // A validation error the approver can do something about is explained, and replaces the
    // technical details
    const messageKey = details?.validationErrors
      ?.map(({ code }) => APPROVE_VALIDATION_MESSAGES[code])
      .find((key) => key);
    setActionError(
      messageKey
        ? { heading, message: t(messageKey) }
        : {
            heading,
            details: { status: httpStatus, time: timestamp, traceId: details?.traceId },
          },
    );
  };

  const findRequestId = (
    resourceIdentifier?: string,
    packageIdentifier?: string,
  ): string | undefined => {
    if (resourceIdentifier) {
      return snapshotRequests.resourceRequests.find(
        (r) => r.resource.identifier === resourceIdentifier,
      )?.id;
    }
    if (packageIdentifier) {
      return snapshotRequests.packageRequests.find((p) => p.package.id === packageIdentifier)?.id;
    }
    return undefined;
  };

  const findResourceRequest = (resourceIdentifier?: string) =>
    snapshotRequests.resourceRequests.find((r) => r.resource.identifier === resourceIdentifier);

  // With version 2 the detail view of a handled request shows the rights that were given, or the
  // rights that were asked for when it was rejected. The rights given come from the answer to the
  // approval. The rights asked for are the ones the approver was shown, since rejecting does not
  // return them
  const toProcessedRequest = (
    key: string,
    status: ProcessedStatus,
    handledAt: string,
    givenRightKeys?: string[],
  ): ProcessedRequest => {
    const resourceRequest = findResourceRequest(key);
    if (!canAdjustRights || !resourceRequest) {
      return { status, handledAt };
    }
    const { requestedRightKeys } = resourceRequest;
    const handledRights: HandledRights = isApprovedStatus(status)
      ? {
          outcome: 'given',
          rightKeys: givenRightKeys?.length ? givenRightKeys : requestedRightKeys,
        }
      : { outcome: 'requested', rightKeys: requestedRightKeys };
    return { status, handledAt, handledRights };
  };

  // A service is approved through version 2 when the approver can choose rights. Its answer says
  // which rights were given, also when none were chosen and what was asked for is given
  const approve = async (
    party: string,
    requestId: string,
    key: string,
    rightKeys?: string[],
  ): Promise<ProcessedRequest> => {
    const result =
      canAdjustRights && findResourceRequest(key)
        ? await approveRequestV2({ party, id: requestId, rightKeys }).unwrap()
        : await approveRequest({ party, id: requestId }).unwrap();
    const status: ProcessedStatus =
      result.status === 'ApprovedWithAdjustments' ? 'approvedWithAdjustments' : 'approved';
    const givenRightKeys = result.approvedRightKeys?.length ? result.approvedRightKeys : rightKeys;
    return toProcessedRequest(key, status, result.lastUpdated, givenRightKeys);
  };

  const handleApprove = async ({
    resourceId,
    packageId,
    rightKeys,
  }: {
    resourceId?: string;
    packageId?: string;
    /** The rights to give when they differ from what was asked for. Only used for a service */
    rightKeys?: string[];
  }) => {
    if (!resourceId && !packageId) return;
    if (resourceId && packageId) return; // Should not happen, but guard against it

    const requestId = findRequestId(resourceId, packageId);
    if (!requestId || !actingParty?.id) return;
    setActionLoading('approve');
    setActionError(null);

    try {
      const id = resourceId ?? packageId ?? '';
      const processed = await approve(actingParty.id, requestId, id, rightKeys);
      setProcessedRequests((prev) => ({ ...prev, [id]: processed }));
      openSnackbar({
        message: t('request_page.request_approved'),
        color: 'success',
      });
    } catch (error) {
      showActionError(t('request_page.approve_failed'), error);
    } finally {
      setActionLoading(null);
    }
  };

  const handleReject = async ({
    resourceId,
    packageId,
  }: {
    resourceId?: string;
    packageId?: string;
  }) => {
    const requestId = findRequestId(resourceId, packageId);
    if (!requestId || !actingParty?.id) return;
    setActionLoading('reject');
    setActionError(null);
    try {
      const result = await rejectRequest({
        party: actingParty.id,
        id: requestId,
      }).unwrap();
      const id = resourceId ?? packageId ?? '';
      setProcessedRequests((prev) => ({
        ...prev,
        [id]: toProcessedRequest(id, 'rejected', result.lastUpdated),
      }));
      openSnackbar({
        message: t('request_page.request_rejected'),
        color: 'success',
      });
    } catch (error) {
      showActionError(t('request_page.reject_failed'), error);
    } finally {
      setActionLoading(null);
    }
  };

  const executeBulkAction = async (
    type: 'approve_all' | 'reject_all',
    items: { id: string; key: string }[],
  ) => {
    if (!actingParty?.id) return;
    const partyUuid = actingParty.id;
    setBulkActionLoading(type === 'approve_all' ? 'approveAll' : 'rejectAll');
    setActionError(null);
    try {
      const results = await Promise.allSettled(
        items.map(async ({ id, key }) => {
          const reject = async () => {
            const result = await rejectRequest({ party: partyUuid, id }).unwrap();
            return toProcessedRequest(key, 'rejected', result.lastUpdated);
          };
          const processed =
            type === 'approve_all' ? await approve(partyUuid, id, key) : await reject();
          setProcessedRequests((prev) => ({ ...prev, [key]: processed }));
        }),
      );
      const failed = results.find((r) => r.status === 'rejected');
      if (failed) {
        showActionError(t(`request_page.${type}_partial_failed`), failed.reason);
      } else {
        // Approve all skips requests the user cannot approve, so the message gives the number
        // approved rather than claiming all were. Reject all handles every pending request.
        const message =
          type === 'approve_all'
            ? t('request_page.approve_all_success', { count: results.length })
            : t('request_page.reject_all_success');
        openSnackbar({ message, color: 'success' });
      }
    } finally {
      setBulkActionLoading(null);
    }
  };

  const handleApproveAll = () =>
    executeBulkAction('approve_all', [
      ...snapshotRequests.resourceRequests
        .filter(
          (r) => !processedRequests[r.resource.identifier] && !lacksRights(r.resource.identifier),
        )
        .map((r) => ({ id: r.id, key: r.resource.identifier })),
      ...snapshotRequests.packageRequests
        .filter(
          (p) => !processedRequests[p.package.id] && !cannotApprove({ packageId: p.package.id }),
        )
        .map((p) => ({ id: p.id, key: p.package.id })),
    ]);

  const handleRejectAll = () =>
    executeBulkAction('reject_all', [
      ...snapshotRequests.resourceRequests
        .filter((r) => !processedRequests[r.resource.identifier])
        .map((r) => ({ id: r.id, key: r.resource.identifier })),
      ...snapshotRequests.packageRequests
        .filter((p) => !processedRequests[p.package.id])
        .map((p) => ({ id: p.id, key: p.package.id })),
    ]);

  const handleSelection = ({
    resource,
    package: pkg,
  }: {
    resource?: ServiceResource;
    package?: AccessPackage;
  }) => {
    setActionError(null);
    if (resource) {
      setSelectedResource(resource);
      setSelectedPackage(null);
    } else if (pkg) {
      setSelectedPackage(pkg);
      setSelectedResource(null);
    }
  };

  const resetSelection = () => {
    setActionError(null);
    setSelectedResource(null);
    setSelectedPackage(null);
  };

  const snapshotResources = snapshotRequests.resourceRequests.map((r) => r.resource);
  const snapshotPackages = snapshotRequests.packageRequests.map((p) => p.package);

  const isLoadingRequests = isLoadingResourceRequests || isLoadingPackageRequests;
  const isFetchingRequests = isFetchingResourceRequests || isFetchingPackageRequests;

  const pendingResourceIds = snapshotResources
    .map((r) => r.identifier)
    .filter((id) => !processedRequests[id]);
  const pendingPackageIds = snapshotPackages
    .map((p) => p.id)
    .filter((id) => !processedRequests[id]);
  const hasPendingRequests = pendingResourceIds.length > 0 || pendingPackageIds.length > 0;
  const hasApprovableRequests =
    pendingResourceIds.some((id) => !lacksRights(id)) ||
    pendingPackageIds.some((id) => !cannotApprove({ packageId: id }));

  const requestsError = createErrorDetails(resourceRequestsError || packageRequestsError);
  const delegationCheckError = createErrorDetails(
    selectedPackage
      ? packageDelegationCheckError
      : resourceDelegationCheckError || packageDelegationCheckError,
  );

  // The snapshot stays empty when nothing was returned, so that case is read from the queries
  const snapshotCount = snapshotResources.length + snapshotPackages.length;
  const hasNoRequests =
    !isFetchingRequests && resourceRequests?.length === 0 && packageRequests?.length === 0;
  const hasMissingRequests =
    !!request?.numberOfRequests &&
    (snapshotCount > 0 ? snapshotCount !== request.numberOfRequests : hasNoRequests);

  return {
    isLoadingRequests,
    isFetchingRequests,
    requestsError,
    hasMissingRequests,
    delegationCheckError,
    actionError,
    snapshotResources,
    snapshotPackages,
    selectedResource,
    selectedPackage,
    resetSelection,
    processedRequests,
    actionLoading,
    bulkActionLoading,
    cannotApprove,
    mustBeApprovedAlone,
    canAdjustRights,
    selectedRequestedRightKeys: findResourceRequest(selectedResource?.identifier)
      ?.requestedRightKeys,
    hasPendingRequests,
    hasApprovableRequests,
    handleClose,
    handleApprove,
    handleReject,
    handleApproveAll,
    handleRejectAll,
    handleSelection,
  };
};

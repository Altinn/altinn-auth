import { useState, useEffect, useMemo } from 'react';

import {
  useGetEnrichedReceivedResourceRequestsQuery,
  useGetEnrichedReceivedResourceRequestsV2Query,
  useGetEnrichedReceivedPackageRequestsQuery,
  useGetEnrichedSentResourceRequestsQuery,
  useGetEnrichedSentPackageRequestsQuery,
  type EnrichedResourceRequest,
  type EnrichedPackageRequest,
  type RequestStatus,
} from '@/rtk/features/requestApi';
import { type ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';
import { type AccessPackage } from '@/rtk/features/accessPackageApi';

import { usePartyRepresentation } from '../../common/PartyRepresentationContext/PartyRepresentationContext';
import type { HandledRights } from '../../common/DelegationModal/utils/rightsUtils';
import { isApprovedStatus, type Request, type ProcessedStatus } from '../types';

export type HandledDirection = 'sent' | 'received';

export type HandledOutcome = {
  status: ProcessedStatus;
  handledAt: string;
  handledByName?: string;
};

/**
 * One handled resource request. Keyed by `requestId` (not by `resource.identifier`) because the same
 * resource can be requested — and approved/rejected — multiple times, producing several distinct rows.
 */
export type HandledResourceItem = {
  requestId: string;
  resource: ServiceResource;
  outcome: HandledOutcome;
  /** The rights that were given or asked for. Only known when the request is read from version 2 */
  handledRights?: HandledRights;
};

/**
 * One handled package request. Keyed by `requestId` (not by `package.id`) — the same package can be
 * requested and handled multiple times, producing several distinct rows.
 */
export type HandledPackageItem = {
  requestId: string;
  package: AccessPackage;
  outcome: HandledOutcome;
};

// Version 1 of the request API reports a request approved with adjustments as Approved
const handledStatus: RequestStatus[] = ['Approved', 'Rejected'];
// Version 2 keeps it as a status of its own, so it must be asked for
const handledStatusV2: RequestStatus[] = ['Approved', 'ApprovedWithAdjustments', 'Rejected'];

// A status that is not known here gives undefined, and the request is left out of the list
const toProcessedStatus = (status: RequestStatus): ProcessedStatus | undefined => {
  if (status === 'Approved') return 'approved';
  if (status === 'ApprovedWithAdjustments') return 'approvedWithAdjustments';
  if (status === 'Rejected') return 'rejected';
  return undefined;
};

// Version 2 says which rights were given when a request was approved, and which were asked for.
// An approval without that information is left out, so it is shown as before.
const toHandledRights = (
  request: EnrichedResourceRequest,
  status: ProcessedStatus,
): HandledRights | undefined => {
  if (!isApprovedStatus(status)) {
    return { outcome: 'requested', rightKeys: request.requestedRightKeys };
  }
  return request.approvedRightKeys?.length
    ? { outcome: 'given', rightKeys: request.approvedRightKeys }
    : undefined;
};

// Most recently handled first.
const byHandledAtDesc = (a: { outcome: HandledOutcome }, b: { outcome: HandledOutcome }): number =>
  b.outcome.handledAt.localeCompare(a.outcome.handledAt);

type SnapshotRequests = {
  resourceRequests: EnrichedResourceRequest[];
  packageRequests: EnrichedPackageRequest[];
};

/**
 * Read-only sibling of `useRequestReview` for already-handled (approved, approved with adjustments or rejected) requests. It loads
 * the enriched requests for the counterparty, keeps a stable snapshot while the modal is open, and
 * derives each item's outcome (status, handled date, handler name) directly from the loaded data —
 * no mutations, delegation checks, or bulk actions.
 *
 * Each item corresponds to a single request, keyed by its request id, so a resource or package that
 * has been handled more than once shows up as one row per handled request.
 */
export const useHandledRequests = (request: Request | null, direction: HandledDirection) => {
  const { actingParty } = usePartyRepresentation();
  const isReceived = direction === 'received';

  // With the feature toggle on, received resource requests are read from version 2 of the request API
  const readFromV2 = window.featureFlags?.enableRequestRightKeys === true;

  // All queries are declared (rules of hooks); only the pair matching `direction` runs.
  const receivedResourceV1 = useGetEnrichedReceivedResourceRequestsQuery(
    { party: actingParty?.id || '', from: request?.partyUuid || '', status: handledStatus },
    { skip: !isReceived || readFromV2 || !actingParty?.id || !request?.partyUuid },
  );
  const receivedResourceV2 = useGetEnrichedReceivedResourceRequestsV2Query(
    { party: actingParty?.id || '', from: request?.partyUuid || '', status: handledStatusV2 },
    { skip: !isReceived || !readFromV2 || !actingParty?.id || !request?.partyUuid },
  );
  const receivedResource = readFromV2 ? receivedResourceV2 : receivedResourceV1;
  const showHandledRights = isReceived && readFromV2;
  const receivedPackage = useGetEnrichedReceivedPackageRequestsQuery(
    { party: actingParty?.id || '', from: request?.partyUuid || '', status: handledStatus },
    { skip: !isReceived || !actingParty?.id || !request?.partyUuid },
  );
  const sentResource = useGetEnrichedSentResourceRequestsQuery(
    { party: actingParty?.id || '', to: request?.partyUuid || '', status: handledStatus },
    { skip: isReceived || !actingParty?.id || !request?.partyUuid },
  );
  const sentPackage = useGetEnrichedSentPackageRequestsQuery(
    { party: actingParty?.id || '', to: request?.partyUuid || '', status: handledStatus },
    { skip: isReceived || !actingParty?.id || !request?.partyUuid },
  );

  const resourceQuery = isReceived ? receivedResource : sentResource;
  const packageQuery = isReceived ? receivedPackage : sentPackage;

  const resourceRequests = resourceQuery.data;
  const packageRequests = packageQuery.data;
  const isLoadingRequests = resourceQuery.isLoading || packageQuery.isLoading;
  const isFetchingRequests = resourceQuery.isFetching || packageQuery.isFetching;
  const loadRequestsError = resourceQuery.isError || packageQuery.isError;

  // Snapshot: capture first non-empty result, keep it stable while the modal is open so rows stay
  // mounted (focus restore on back) and don't flicker on background refetches.
  const [snapshotRequests, setSnapshotRequests] = useState<SnapshotRequests>({
    resourceRequests: [],
    packageRequests: [],
  });
  const [selectedResourceItem, setSelectedResourceItem] = useState<HandledResourceItem | null>(
    null,
  );
  const [selectedPackageItem, setSelectedPackageItem] = useState<HandledPackageItem | null>(null);

  // Reset when switching to a different party or direction (not on every object reference change)
  const requestPartyUuid = request?.partyUuid;
  useEffect(() => {
    setSnapshotRequests({ resourceRequests: [], packageRequests: [] });
    setSelectedResourceItem(null);
    setSelectedPackageItem(null);
  }, [requestPartyUuid, direction]);

  useEffect(() => {
    if (
      !isFetchingRequests &&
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
    isFetchingRequests,
    snapshotRequests.resourceRequests.length,
    snapshotRequests.packageRequests.length,
  ]);

  const handledResources = useMemo<HandledResourceItem[]>(() => {
    return snapshotRequests.resourceRequests
      .reduce<HandledResourceItem[]>((items, req) => {
        const status = toProcessedStatus(req.status);
        if (status) {
          items.push({
            requestId: req.id,
            resource: req.resource,
            outcome: { status, handledAt: req.lastUpdated, handledByName: req.lastUpdatedByName },
            handledRights: showHandledRights ? toHandledRights(req, status) : undefined,
          });
        }
        return items;
      }, [])
      .sort(byHandledAtDesc);
  }, [snapshotRequests, showHandledRights]);

  const handledPackages = useMemo<HandledPackageItem[]>(() => {
    return snapshotRequests.packageRequests
      .reduce<HandledPackageItem[]>((items, req) => {
        const status = toProcessedStatus(req.status);
        if (status) {
          items.push({
            requestId: req.id,
            package: req.package,
            outcome: { status, handledAt: req.lastUpdated, handledByName: req.lastUpdatedByName },
          });
        }
        return items;
      }, [])
      .sort(byHandledAtDesc);
  }, [snapshotRequests]);

  const handleSelection = ({
    resourceItem,
    packageItem,
  }: {
    resourceItem?: HandledResourceItem;
    packageItem?: HandledPackageItem;
  }) => {
    if (resourceItem) {
      setSelectedResourceItem(resourceItem);
      setSelectedPackageItem(null);
    } else if (packageItem) {
      setSelectedPackageItem(packageItem);
      setSelectedResourceItem(null);
    }
  };

  const resetSelection = () => {
    setSelectedResourceItem(null);
    setSelectedPackageItem(null);
  };

  return {
    isLoadingRequests,
    isFetchingRequests,
    loadRequestsError,
    handledResources,
    handledPackages,
    selectedResourceItem,
    selectedPackageItem,
    handleSelection,
    resetSelection,
  };
};

import { useEffect, useState } from 'react';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import {
  type DelegationCheckedRight,
  type ServiceResource,
  useDelegationCheckQuery,
  useGetResourceRightsMetaQuery,
  useGetResourceRightsQuery,
} from '@/rtk/features/singleRights/singleRightsApi';
import { createErrorDetails } from '@/features/amUI/common/TechnicalErrorParagraphs/TechnicalErrorParagraphs';
import type { RequestDto } from '@/rtk/features/requestApi';

import { usePartyRepresentation } from '../../../PartyRepresentationContext/PartyRepresentationContext';
import { mapRightsToChipRights, type ChipRight, type HandledRights } from '../../utils/rightsUtils';
import { getInheritedStatus } from '../../../useInheritedStatus';

import { useHasResourceCheck } from './useHasResourceCheck';

export const useSingleRightsDelegationRightsData = ({
  resource,
  isRequest = false,
  pendingRequest,
  handledRights,
}: {
  resource: ServiceResource;
  isRequest?: boolean;
  /** The request being made or approved: its requested rights are the ones checked */
  pendingRequest?: Pick<RequestDto, 'requestedRightKeys'>;
  handledRights?: HandledRights;
}) => {
  const { toParty, fromParty, actingParty } = usePartyRepresentation();
  const [rights, setRights] = useState<ChipRight[]>([]);
  const [hasAccess, setHasAccess] = useState(false);

  const { hasResourceAccess, isLoading: isResourceAccessLoading } = useHasResourceCheck(
    resource.identifier,
  );

  const {
    data: resourceRights,
    isFetching: isResourceRightsFetching,
    isLoading: isResourceRightsLoading,
  } = useGetResourceRightsQuery(
    {
      actingParty: actingParty?.id || '',
      from: fromParty?.id || '',
      to: toParty?.id || '',
      resourceId: resource.identifier,
    },
    { skip: !toParty || !fromParty || !actingParty || !resource.identifier || !hasResourceAccess },
  );

  const {
    data: rightsMeta,
    isLoading: isRightsMetaLoading,
    isError: isRightsMetaError,
    error: rightsMetaError,
  } = useGetResourceRightsMetaQuery(
    { resourceId: resource.identifier },
    { skip: !resource.identifier },
  );

  const {
    data: delegationCheckedActions,
    isError: isDelegationCheckError,
    error: delegationCheckError,
    isLoading: isDelegationCheckLoading,
  } = useDelegationCheckQuery(
    { resourceId: resource.identifier },
    // What the user can give does not matter for a request that is already handled
    { skip: !resource.identifier || isRequest || !!handledRights },
  );

  // A handled request shows the rights that were given or asked for, not what the receiver has. So
  // it does not wait for those, which are read again when a request is approved
  const isLoading =
    isResourceAccessLoading ||
    isRightsMetaLoading ||
    isDelegationCheckLoading ||
    (hasResourceAccess && isResourceRightsLoading && !handledRights);

  const isRightsMetaEmpty =
    !isRightsMetaLoading &&
    !isRightsMetaError &&
    Array.isArray(rightsMeta) &&
    rightsMeta.length === 0;

  const rightsMetaErrorDetails = isRightsMetaError ? createErrorDetails(rightsMetaError) : null;
  const rightsMetaTechnicalErrorDetails = isRightsMetaEmpty
    ? { status: 'empty response', time: new Date().toISOString() }
    : isRightsMetaError
      ? {
          status: rightsMetaErrorDetails?.status ?? 'no status',
          time: rightsMetaErrorDetails?.time ?? new Date().toISOString(),
        }
      : null;

  useEffect(() => {
    if (!isResourceRightsFetching) {
      const hasDirectOrIndirectRights =
        hasResourceAccess &&
        resourceRights &&
        (resourceRights.directRights.length > 0 || resourceRights.indirectRights.length > 0);
      setHasAccess(!!hasDirectOrIndirectRights);
    }
  }, [resourceRights, isResourceRightsFetching, hasResourceAccess]);

  useEffect(() => {
    if (!rightsMeta || rightsMeta.length === 0) return;

    if (handledRights) {
      const handledKeys = handledRights.rightKeys ?? [];
      setRights(
        mapRightsToChipRights(
          rightsMeta,
          rightsMeta.map((right) => ({ right, result: true, reasonCodes: [] })),
          {
            isChecked: (right) => handledKeys.length === 0 || handledKeys.includes(right.right.key),
          },
        ),
      );
      return;
    }

    if (!delegationCheckedActions && !isDelegationCheckError && !isRequest) return;

    // Every right can be requested; the backend rejects the ones that cannot be delegated
    const checkedActions = isRequest
      ? rightsMeta.map((right) => ({ right, result: true, reasonCodes: [] }))
      : delegationCheckedActions;
    const isRequested = (rightKey: string) =>
      !!pendingRequest &&
      (!pendingRequest.requestedRightKeys?.length ||
        pendingRequest.requestedRightKeys.includes(rightKey));

    // In a request, whether it is being made or approved, rights already given cannot be taken away
    const locksGivenRights = isRequest || !!pendingRequest;

    if (hasAccess && resourceRights) {
      const isDelegated = (right: DelegationCheckedRight) =>
        resourceRights.directRights.some((r) => r.right.key === right.right.key) ||
        resourceRights.indirectRights.some((r) => r.right.key === right.right.key);
      setRights(
        mapRightsToChipRights(rightsMeta, checkedActions, {
          isDelegated,
          // A requested right is checked only when it can be given, as when nothing is given yet
          isChecked: (right) =>
            isDelegated(right) || (right.result === true && isRequested(right.right.key)),
          isLocked: (right) => locksGivenRights && isDelegated(right),
          isInherited: (rightKey) =>
            resourceRights.indirectRights.some((r) => r.right.key === rightKey),
          getInheritedReason: (rightKey) => {
            const indirectRight = resourceRights.indirectRights.find(
              (r) => r.right.key === rightKey,
            );
            const inheritedStatus = getInheritedStatus({
              permissions: indirectRight?.permissions,
              actingParty,
              fromParty,
              toParty,
            });
            return inheritedStatus.length > 0
              ? {
                  toParty: formatEntityDisplayName(toParty),
                  viaParty: formatEntityDisplayName(inheritedStatus[0].via),
                  reason: inheritedStatus[0].type,
                }
              : undefined;
          },
        }),
      );
    } else {
      setRights(
        mapRightsToChipRights(rightsMeta, checkedActions, {
          // A right can be chosen when it is requested, or when the user can give it
          isChecked: (right) =>
            (isRequest || right.result === true) &&
            (!pendingRequest || isRequested(right.right.key)),
        }),
      );
    }
  }, [
    rightsMeta,
    delegationCheckedActions,
    isDelegationCheckError,
    resource.identifier,
    hasAccess,
    resourceRights,
    isRequest,
    pendingRequest,
    toParty,
    handledRights,
  ]);

  return {
    rights,
    setRights,
    hasAccess,
    isLoading,
    isDelegationCheckLoading,
    isDelegationCheckError,
    delegationCheckError,
    delegationCheckedActions,
    rightsMetaTechnicalErrorDetails,
  };
};

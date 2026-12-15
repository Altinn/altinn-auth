import { useState, useEffect } from 'react';
import { useSnackbar } from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';

import {
  useCreateResourceRequestMutation,
  useCreateResourceRequestV2Mutation,
  useGetSentRequestsQuery,
  useGetSentResourceRequestsV2Query,
  useUpdateResourceRequestMutation,
  useWithdrawRequestMutation,
} from '@/rtk/features/requestApi';
import {
  getRequestPartyQueryParams,
  getSingleRightRequestId,
} from '@/resources/utils/singleRightRequestUtils';
import { getActionError } from '@/resources/hooks/useActionError';
import { type ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';

const INVALID_RIGHT_KEY_CODES = ['AM.VLD-00054', 'AM.VLD-00055'];

interface UseSingleRightRequestsProps {
  canRequestRights?: boolean;
  actingPartyUuid?: string;
  fromPartyUuid?: string;
  onCreateRequestError?: (resource: ServiceResource) => void;
  onDeleteRequestSuccess?: (resource: ServiceResource) => void;
  onDeleteRequestError?: (resource: ServiceResource) => void;
}

export const useSingleRightRequests = ({
  canRequestRights,
  actingPartyUuid,
  fromPartyUuid,
  onCreateRequestError,
  onDeleteRequestSuccess,
  onDeleteRequestError,
}: UseSingleRightRequestsProps) => {
  const [loadingByResourceId, setLoadingByResourceId] = useState<
    Record<string, boolean | 'update'>
  >({});

  const requestQueryParams = getRequestPartyQueryParams(actingPartyUuid, fromPartyUuid);

  const { openSnackbar } = useSnackbar();
  const { t } = useTranslation();

  const canChooseRights = window.featureFlags?.enableRequestRightKeys === true;
  const skipRequests = !canRequestRights || !requestQueryParams?.party || !requestQueryParams?.to;

  const v1Requests = useGetSentRequestsQuery(
    {
      ...requestQueryParams,
      status: ['Pending'],
      type: 'resource',
    },
    { skip: skipRequests || canChooseRights },
  );
  const v2Requests = useGetSentResourceRequestsV2Query(
    { ...requestQueryParams, status: ['Pending'] },
    { skip: skipRequests || !canChooseRights },
  );
  const {
    data: singleRightRequests,
    isFetching: isRefetching,
    isLoading: isLoadingRequests,
    isError: isLoadError,
  } = canChooseRights ? v2Requests : v1Requests;

  useEffect(() => {
    // Clear loading states when query refetch completes, or if pending requests fail to load (might happen after a create or delete)
    if (!isRefetching || isLoadError) {
      setLoadingByResourceId({});
    }
  }, [isRefetching, isLoadError]);

  const [createNewRequest] = useCreateResourceRequestMutation();
  const [createNewRequestV2] = useCreateResourceRequestV2Mutation();
  const [updateSentRequest] = useUpdateResourceRequestMutation();
  const [deleteSentRequest] = useWithdrawRequestMutation();

  const getRequestId = (resourceId: string): string | undefined => {
    return getSingleRightRequestId(singleRightRequests, resourceId, requestQueryParams?.to);
  };

  const getRightKeysErrorMessage = (error: unknown) => {
    const { httpStatus, details } = getActionError(error);
    if (details?.validationErrors?.some(({ code }) => INVALID_RIGHT_KEY_CODES.includes(code))) {
      return t('delegation_modal.request.invalid_rights_error');
    }
    if (httpStatus === '409') return t('delegation_modal.request.conflicting_request_error');
    return undefined;
  };

  const createRequest = (resource: ServiceResource, rightKeys?: string[]) => {
    setLoadingByResourceId((prev) => ({
      ...prev,
      [resource.identifier]: true,
    }));

    const args = { ...requestQueryParams, resource: resource.identifier };
    (canChooseRights ? createNewRequestV2({ ...args, rightKeys }) : createNewRequest(args))
      .unwrap()
      .then(() =>
        openSnackbar({
          message: t('delegation_modal.request.sent_request_success', {
            resource: resource.title,
          }),
          color: 'success',
        }),
      )
      .catch((error) => {
        setLoadingByResourceId((prev) => ({
          ...prev,
          [resource.identifier]: false,
        }));
        if (onCreateRequestError) {
          onCreateRequestError(resource);
        } else {
          openSnackbar({
            message:
              getRightKeysErrorMessage(error) ??
              t('delegation_modal.request.sent_request_error', {
                resource: resource.title,
              }),
            color: 'danger',
          });
        }
      });
  };

  const updateRequest = (resource: ServiceResource, rightKeys: string[]) => {
    const requestId = getRequestId(resource.identifier);
    if (!requestId) return;

    setLoadingByResourceId((prev) => ({
      ...prev,
      [resource.identifier]: 'update',
    }));

    updateSentRequest({ party: requestQueryParams.party, id: requestId, rightKeys })
      .unwrap()
      .then(() =>
        openSnackbar({
          message: t('delegation_modal.request.update_request_success', {
            resource: resource.title,
          }),
          color: 'success',
        }),
      )
      .catch((error) => {
        setLoadingByResourceId((prev) => ({
          ...prev,
          [resource.identifier]: false,
        }));
        openSnackbar({
          message:
            getRightKeysErrorMessage(error) ??
            t('delegation_modal.request.update_request_error', {
              resource: resource.title,
            }),
          color: 'danger',
        });
      });
  };

  const deleteRequest = (resource: ServiceResource) => {
    const requestId = getRequestId(resource.identifier);
    if (!requestId) {
      openSnackbar({
        message: t('delegation_modal.request.withdraw_request_error', {
          resource: resource.title,
        }),
        color: 'danger',
      });
      return;
    }

    setLoadingByResourceId((prev) => ({
      ...prev,
      [resource.identifier]: true,
    }));

    deleteSentRequest({
      party: requestQueryParams.party,
      id: requestId,
    })
      .unwrap()
      .then(() => {
        onDeleteRequestSuccess?.(resource);
        openSnackbar({
          message: t('delegation_modal.request.withdraw_request_success', {
            resource: resource.title,
          }),
          color: 'success',
        });
      })
      .catch(() => {
        setLoadingByResourceId((prev) => ({
          ...prev,
          [resource.identifier]: false,
        }));
        if (onDeleteRequestError) {
          onDeleteRequestError(resource);
        } else {
          openSnackbar({
            message: t('delegation_modal.request.withdraw_request_error', {
              resource: resource.title,
            }),
            color: 'danger',
          });
        }
      });
  };

  const isLoadingRequest = (resourceId: string): boolean => {
    return !!loadingByResourceId[resourceId];
  };

  return {
    createRequest,
    updateRequest,
    deleteRequest,
    hasPendingRequest: (resourceId: string) => !!getRequestId(resourceId),
    getPendingRequest: (resourceId: string) => {
      const requestId = getRequestId(resourceId);
      return singleRightRequests?.find((r) => r.id === requestId);
    },
    isLoadingRequest,
    isUpdatingRequest: (resourceId: string) => loadingByResourceId[resourceId] === 'update',
    singleRightRequests,
    isLoadingRequests,
  };
};

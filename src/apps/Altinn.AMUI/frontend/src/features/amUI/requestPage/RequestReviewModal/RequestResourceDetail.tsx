import { useRef, useState } from 'react';
import { DsButton } from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';

import type { PartyEntity } from '@/dataObjects/dtos/Party';
import type { ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';

import type { ProcessedStatus } from '../types';
import { ResourceInfo } from '../../common/DelegationModal/SingleRights/ResourceInfo';
import {
  PartyRepresentationProvider,
  usePartyRepresentation,
} from '../../common/PartyRepresentationContext/PartyRepresentationContext';
import { DelegationAction } from '../../common/DelegationModal/EditModal';
import type {
  ApprovalSelection,
  HandledRights,
} from '../../common/DelegationModal/utils/rightsUtils';

import { ProcessedStatusInfo } from './ProcessedStatusInfo';
import classes from './RequestReviewModal.module.css';

interface RequestResourceDetailProps {
  resource: ServiceResource;
  processedStatus?: ProcessedStatus;
  handledAt?: string;
  handledByName?: string;
  actionLoading?: 'approve' | 'reject' | null;
  /** Called with the rights to give when they differ from what was asked for */
  onApprove?: (rightKeys?: string[]) => void;
  onReject?: () => void;
  cannotApprove?: boolean;
  toPartyName: string;
  /** For a handled request: the rights that were given or asked for */
  handledRights?: HandledRights;
  /** Lets the approver choose which rights to give */
  canAdjustRights?: boolean;
  /** The rights asked for. Empty, null or left out means the whole service */
  requestedRightKeys?: string[] | null;
  /**
   * The one who asks. When the approver can choose rights, the rights this one already has are
   * shown as given. Must keep its identity between renders.
   */
  requester?: PartyEntity;
}

export const RequestResourceDetail = ({
  resource,
  processedStatus,
  handledAt,
  handledByName,
  actionLoading,
  onApprove,
  onReject,
  cannotApprove,
  toPartyName,
  handledRights,
  canAdjustRights,
  requestedRightKeys,
  requester,
}: RequestResourceDetailProps) => {
  const { t } = useTranslation();
  const { actingParty } = usePartyRepresentation();
  const openedUnprocessed = useRef(!processedStatus);
  const [selection, setSelection] = useState<ApprovalSelection>();
  const adjustsRights = canAdjustRights && !processedStatus;
  const isAdjusted = adjustsRights && selection?.isAdjusted;

  const resourceInfo = (
    <ResourceInfo
      resource={resource}
      toPartyName={toPartyName}
      availableActions={[DelegationAction.APPROVE]}
      handledRights={handledRights}
      requestedRightKeys={requestedRightKeys}
      onApprovalSelectionChange={adjustsRights ? setSelection : undefined}
    />
  );

  return (
    <>
      {/* The page knows who gives the rights, not who gets them. Naming the one who asks as the
          receiver makes the service view fetch the rights that one already has. It stays in place
          after the request is handled, so that the view is not built anew */}
      {canAdjustRights && requester && actingParty ? (
        <PartyRepresentationProvider
          fromPartyUuid={actingParty.id}
          actingPartyUuid={actingParty.id}
          toPartyOverride={requester}
        >
          {resourceInfo}
        </PartyRepresentationProvider>
      ) : (
        resourceInfo
      )}
      {processedStatus ? (
        <ProcessedStatusInfo
          status={processedStatus}
          handledAt={handledAt}
          handledByName={handledByName}
          autoFocus={openedUnprocessed.current}
        />
      ) : (
        <div className={classes.actionButtons}>
          <DsButton
            data-size='sm'
            onClick={() => onApprove?.(isAdjusted ? selection?.rightKeys : undefined)}
            // Approving nothing is not possible. With nothing chosen and nothing adjusted, the one
            // who asks already has the rights, and the request can be approved as it is
            disabled={
              !!actionLoading || cannotApprove || (isAdjusted && selection?.rightKeys.length === 0)
            }
            loading={actionLoading === 'approve'}
          >
            {isAdjusted
              ? t('request_page.approve_with_adjustments')
              : t('request_page.approve_request')}
          </DsButton>
          <DsButton
            data-size='sm'
            data-color='danger'
            variant='secondary'
            onClick={onReject}
            disabled={!!actionLoading}
            loading={actionLoading === 'reject'}
          >
            {t('request_page.reject_request')}
          </DsButton>
        </div>
      )}
    </>
  );
};

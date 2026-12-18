import { useRef, useState } from 'react';
import { DsButton } from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';

import type { ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';

import type { ProcessedStatus } from '../types';
import { ResourceInfo } from '../../common/DelegationModal/SingleRights/ResourceInfo';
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
}: RequestResourceDetailProps) => {
  const { t } = useTranslation();
  const openedUnprocessed = useRef(!processedStatus);
  const [selection, setSelection] = useState<ApprovalSelection>();
  const adjustsRights = canAdjustRights && !processedStatus;
  const isAdjusted = adjustsRights && selection?.isAdjusted;

  return (
    <>
      <ResourceInfo
        resource={resource}
        toPartyName={toPartyName}
        availableActions={[DelegationAction.APPROVE]}
        handledRights={handledRights}
        requestedRightKeys={requestedRightKeys}
        onApprovalSelectionChange={adjustsRights ? setSelection : undefined}
      />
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
            disabled={
              !!actionLoading ||
              cannotApprove ||
              (adjustsRights && selection?.rightKeys.length === 0)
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

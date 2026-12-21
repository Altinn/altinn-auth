import React from 'react';
import { Trans, useTranslation } from 'react-i18next';
import { DsAlert, DsHeading, DsParagraph } from '@altinn/altinn-components';

import { useIsMobileOrSmaller } from '@/resources/utils/screensizeUtils';

import { DelegationAction } from '../EditModal';
import { type ChipRight, type HandledRights } from '../utils/rightsUtils';

import { RightsChipList } from './RightsChipList';
import classes from './ResourceInfo.module.css';

interface RightsSectionProps {
  rights: ChipRight[];
  setRights: React.Dispatch<React.SetStateAction<ChipRight[]>>;
  undelegableActions: string[];
  requestedUndelegableActions?: string[];
  isDelegationCheckLoading: boolean;
  toName?: string;
  availableActions: DelegationAction[] | undefined;
  delegationError: 'delegate' | 'revoke' | 'edit' | null;
  missingAccess: string | null;
  hasAccessAndNoChanges?: boolean;
  allAccessTitle?: string;
  actionDescription?: string;
  editable?: boolean;
  /** Set for a request that is already handled: whether the rights shown were given or only asked for */
  handledOutcome?: HandledRights['outcome'];
}

export const RightsSection = ({
  rights,
  setRights,
  undelegableActions,
  requestedUndelegableActions,
  isDelegationCheckLoading,
  toName,
  availableActions,
  delegationError,
  missingAccess,
  hasAccessAndNoChanges,
  allAccessTitle,
  actionDescription,
  editable = availableActions?.includes(DelegationAction.DELEGATE),
  handledOutcome,
}: RightsSectionProps) => {
  const { t } = useTranslation();
  const isSmall = useIsMobileOrSmaller();

  const isRequest = availableActions?.includes(DelegationAction.REQUEST);
  const isApprove = availableActions?.includes(DelegationAction.APPROVE);

  const rightsDescription = () => {
    if (handledOutcome) {
      return handledOutcome === 'given'
        ? t('delegation_modal.actions.given_action_description')
        : t('delegation_modal.actions.requested_action_description');
    }
    if (isRequest) {
      return editable
        ? t('delegation_modal.actions.request_select_action_description')
        : t('delegation_modal.actions.request_action_description');
    }
    if (isApprove) {
      return editable
        ? t('delegation_modal.actions.approve_select_action_description')
        : t('delegation_modal.actions.approve_action_description');
    }
    return actionDescription ?? t('delegation_modal.actions.action_description');
  };

  const getListItemHeading = (hasAccessAndNoChanges?: boolean, isSingleRightRequest?: boolean) => {
    if (handledOutcome === 'given') return 'delegation_modal.name_received';
    if (handledOutcome === 'requested') return 'delegation_modal.name_requested';
    if (hasAccessAndNoChanges) return 'delegation_modal.name_has_the_following';
    if (isSingleRightRequest) return 'delegation_modal.name_requests_access_to';
    return 'delegation_modal.name_will_receive';
  };

  return (
    <>
      {delegationError && (
        <DsAlert
          data-color='danger'
          data-size='sm'
        >
          <DsHeading
            level={3}
            data-size='xs'
          >
            {t('delegation_modal.technical_error_message.heading')}
          </DsHeading>
          <DsParagraph>
            {delegationError !== 'revoke' &&
              `${t('delegation_modal.technical_error_message.message')} ${t('delegation_modal.technical_error_message.all_failed', { name: toName })}`}
            {delegationError === 'revoke' &&
              t('delegation_modal.technical_error_message.revoke_failed')}
          </DsParagraph>
        </DsAlert>
      )}
      {missingAccess && (
        <DsAlert
          data-color='info'
          data-size='sm'
        >
          {missingAccess}
        </DsAlert>
      )}
      <div className={classes.rightsSection}>
        <DsHeading
          level={4}
          data-size={isSmall ? '2xs' : 'xs'}
        >
          <Trans
            i18nKey={getListItemHeading(hasAccessAndNoChanges, isRequest)}
            values={{ name: toName }}
            components={{ strong: <strong /> }}
          />
        </DsHeading>
        <RightsChipList
          rights={rights}
          setRights={setRights}
          description={rightsDescription()}
          allAccessTitle={allAccessTitle ?? t('delegation_modal.actions.access_to_all')}
          undelegableActions={undelegableActions}
          requestedUndelegableActions={requestedUndelegableActions}
          showUndelegable={
            availableActions?.includes(DelegationAction.DELEGATE) || (isApprove && editable)
          }
          editable={editable}
          lockedForName={isApprove ? toName : undefined}
          isLoading={isDelegationCheckLoading}
          undelegableHeadingLevel={5}
        />
      </div>
    </>
  );
};

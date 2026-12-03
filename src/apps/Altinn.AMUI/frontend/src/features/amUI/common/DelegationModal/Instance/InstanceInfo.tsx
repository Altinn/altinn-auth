import * as React from 'react';
import { DsButton } from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import { useIsMobileOrSmaller } from '@/resources/utils/screensizeUtils';
import { StatusMessageForScreenReader } from '@/components/StatusMessageForScreenReader/StatusMessageForScreenReader';
import {
  type DialogLookup,
  useDelegateInstanceRightsMutation,
  useUpdateInstanceRightsMutation,
  useRemoveInstanceMutation,
} from '@/rtk/features/instanceApi';
import type { ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';
import type { PartyEntity } from '@/dataObjects/dtos/Party';
import type { Permissions } from '@/dataObjects/dtos/accessPackage';

import { createErrorDetails } from '../../TechnicalErrorParagraphs/TechnicalErrorParagraphs';
import { StatusSection } from '../../StatusSection/StatusSection';
import { LoadingAnimation } from '../../LoadingAnimation/LoadingAnimation';
import { usePartyRepresentation } from '../../PartyRepresentationContext/PartyRepresentationContext';
import { getMissingAccessMessage } from '../missingAccessUtils';
import { useRightsSection } from '../utils/useRightsSection';
import { DelegationAction } from '../EditModal';
import { LastModifiedInfo } from '../LastModifiedInfo';
import { RightsSection } from '../SingleRights/RightsSection';
import { ResourceAlert } from '../SingleRights/ResourceAlert';
import { ResourceInfoSkeleton } from '../SingleRights/ResourceInfoSkeleton';
import { InstanceDescription } from '../../InstanceDescription/InstanceDescription';
import { focusFirstEnabledButton, useRestoreFocusAfterSettled } from '../../RestoreFocus';

import { useInstanceDelegationRightsData } from './useInstanceDelegationRightsData';
import classes from './InstanceInfo.module.css';

export interface InstanceInfoProps {
  resource: ServiceResource;
  instanceUrn: string;
  dialogLookup?: DialogLookup;
  toParty?: Pick<PartyEntity, 'id' | 'name' | 'type'>;
  availableActions?: DelegationAction[];
  permissions?: Permissions[];
  onSuccess?: () => void;
}

export const InstanceInfo = ({
  resource,
  instanceUrn,
  dialogLookup,
  toParty: toPartyProp,
  availableActions,
  permissions,
  onSuccess,
}: InstanceInfoProps) => {
  const { t } = useTranslation();
  const isSmall = useIsMobileOrSmaller();
  const { toParty: toPartyContext, fromParty, actingParty } = usePartyRepresentation();
  const toParty = toPartyProp ?? toPartyContext;
  const toPartyUuid = toParty?.id ?? '';

  const hasDelegateAction = availableActions?.includes(DelegationAction.DELEGATE);
  const canRevoke = availableActions?.includes(DelegationAction.REVOKE) ?? false;

  const toName = formatEntityDisplayName(toParty);

  const {
    rights,
    setRights,
    hasAccess,
    hasDirectAccess,
    isLoading,
    delegationCheckedRights,
    delegationCheckError,
    errorDetails,
  } = useInstanceDelegationRightsData({
    resourceId: resource.identifier,
    instanceUrn,
    fromPartyUuid: fromParty?.id,
    toPartyUuid,
    mode: canRevoke ? 'edit' : 'delegate',
  });

  const [delegateInstance] = useDelegateInstanceRightsMutation();
  const [updateInstance] = useUpdateInstanceRightsMutation();
  const [removeInstance] = useRemoveInstanceMutation();

  const onDelegate = (
    actionKeys: string[],
    onSuccess: () => void,
    onError: (error: any) => void,
  ) => {
    if (!actingParty) return;
    delegateInstance({
      party: actingParty.id,
      to: toPartyUuid,
      resource: resource.identifier,
      instance: instanceUrn,
      input: { directRightKeys: actionKeys },
    })
      .unwrap()
      .then(onSuccess)
      .catch(onError);
  };

  const onUpdate = (actionKeys: string[], onSuccess: () => void, onError: (error: any) => void) => {
    if (!actingParty) return;
    updateInstance({
      party: actingParty.id,
      to: toPartyUuid,
      resource: resource.identifier,
      instance: instanceUrn,
      actionKeys,
    })
      .unwrap()
      .then(onSuccess)
      .catch(onError);
  };

  const onRevoke = (onSuccess: () => void, onError: (error: any) => void) => {
    if (!actingParty || !fromParty) return;
    removeInstance({
      party: actingParty.id,
      from: fromParty.id,
      to: toPartyUuid,
      resource: resource.identifier,
      instance: instanceUrn,
    })
      .unwrap()
      .then(onSuccess)
      .catch(onError);
  };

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
    onDelegate: onSuccess,
    actions: {
      delegate: onDelegate,
      update: onUpdate,
      revoke: onRevoke,
    },
  });

  const rawMissingAccess = delegationCheckedRights
    ? getMissingAccessMessage(
        delegationCheckedRights,
        t,
        resource?.resourceOwnerName,
        actingParty?.name,
      )
    : null;

  const missingAccess = isActionLoading || delegationError ? null : rawMissingAccess;

  const delegationCheckErrorDetails = delegationCheckError
    ? createErrorDetails(delegationCheckError)
    : null;
  const technicalErrorDetails = errorDetails ?? (hasAccess ? null : delegationCheckErrorDetails);

  // Delegate/update/revoke swap the edit buttons for a loading then success animation in place,
  // dropping focus to the dialog body. Once it settles, return focus to whichever button remains.
  const actionsRef = React.useRef<HTMLDivElement>(null);
  useRestoreFocusAfterSettled({
    isSettled: !isActionLoading && !isActionSuccess,
    requestWhen: isActionLoading,
    onRestore: () => focusFirstEnabledButton(actionsRef.current),
  });

  const hasDelegableRights = rights.some((r) => r.delegable);
  const showMissingRightsStatus = !hasAccess && rights.length > 0 && !hasDelegableRights;
  const cannotDelegateHere = resource?.delegable === false;

  const displayResourceAlert =
    !!technicalErrorDetails ||
    (hasDelegateAction &&
      !hasAccess &&
      (!!delegationCheckError ||
        resource?.delegable === false ||
        (rights.length > 0 && !rights.some((r) => r.delegable === true))));

  return (
    <>
      <StatusMessageForScreenReader politenessSetting='assertive'>
        {delegationError
          ? delegationError === 'revoke'
            ? t('delegation_modal.technical_error_message.revoke_failed')
            : t('delegation_modal.technical_error_message.message')
          : (missingAccess ?? '')}
      </StatusMessageForScreenReader>
      <div>
        <InstanceDescription
          resource={resource}
          instanceData={{
            instance: {
              refId: instanceUrn,
              type: null,
            },
            dialogLookup,
          }}
          fromParty={fromParty}
          titleLevel={2}
          statusSection={
            <div
              className={classes.resourceInfo}
              data-size={isSmall ? 'xs' : 'md'}
            >
              <StatusSection
                userHasAccess={hasAccess}
                showDelegationCheckWarning={showMissingRightsStatus}
                cannotDelegateHere={cannotDelegateHere}
                toPartyName={toName}
              />
            </div>
          }
        />

        {isActionLoading || isActionSuccess ? (
          <LoadingAnimation
            isLoading={isActionLoading}
            displaySuccess={isActionSuccess}
          />
        ) : isLoading ? (
          <ResourceInfoSkeleton />
        ) : (
          <>
            {displayResourceAlert ? (
              <ResourceAlert
                error={technicalErrorDetails}
                rightReasons={rights.flatMap((r) => r.delegationReasons)}
                resource={resource}
                className={classes.resourceAlert}
              />
            ) : (
              <RightsSection
                rights={rights}
                setRights={setRights}
                undelegableActions={undelegableActions}
                isDelegationCheckLoading={isLoading}
                toName={toName}
                availableActions={availableActions}
                delegationError={delegationError}
                missingAccess={missingAccess && hasDelegateAction ? missingAccess : null}
                hasAccessAndNoChanges={hasDirectAccess && !hasUnsavedChanges}
                allAccessTitle={t('delegation_modal.instance_actions.access_to_all')}
                actionDescription={t('delegation_modal.instance_actions.action_description')}
              />
            )}
            <div
              ref={actionsRef}
              className={classes.editButtons}
            >
              {hasDelegateAction && (
                <DsButton
                  data-size='sm'
                  disabled={
                    isActionLoading ||
                    displayResourceAlert ||
                    !rights.some((r) => r.checked === true) ||
                    !hasUnsavedChanges
                  }
                  onClick={hasDirectAccess ? saveEditedRights : delegateChosenRights}
                >
                  {hasDirectAccess ? t('common.update_poa') : t('common.give_poa')}
                </DsButton>
              )}
              {canRevoke && hasDirectAccess && !!toParty && (
                <DsButton
                  data-size='sm'
                  variant='secondary'
                  onClick={revokeResource}
                  disabled={
                    isActionLoading ||
                    !rights.some((r) => r.delegated === true && r.inherited !== true)
                  }
                  data-color='danger'
                >
                  {t('common.delete_poa')}
                </DsButton>
              )}
              {hasAccess && <LastModifiedInfo permissions={permissions} />}
            </div>
          </>
        )}
      </div>
    </>
  );
};

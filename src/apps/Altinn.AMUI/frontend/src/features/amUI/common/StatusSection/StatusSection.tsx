import {
  Buildings3FillIcon,
  ExclamationmarkTriangleFillIcon,
  HourglassTopFilledIcon,
  PadlockLockedFillIcon,
} from '@navikt/aksel-icons';
import { Avatar, Button, DsParagraph, DsPopover } from '@altinn/altinn-components';
import { useContext, useId } from 'react';
import { Trans, useTranslation } from 'react-i18next';

import { PartyType } from '@/dataObjects/dtos/Party';
import { formatEntityDisplayName, getAvatarType } from '@/resources/utils/reporteeUtils';

import { PartyRepresentationContext } from '../PartyRepresentationContext/PartyRepresentationContext';
import { InheritedStatusType, type InheritedStatusMessageType } from '../useInheritedStatus';
import { useRoleMetadata } from '../UserRoles/useRoleMetadata';

import classes from './StatusSection.module.css';

const STATUS_TRANSLATION_KEYS: Record<InheritedStatusType, string> = {
  [InheritedStatusType.ViaRole]: 'status_section.access_status.via_role',
  [InheritedStatusType.ViaConnection]: 'status_section.access_status.via_connection',
  [InheritedStatusType.ViaKeyRole]: 'status_section.access_status.via_keyrole',
  [InheritedStatusType.ViaER]: 'status_section.access_status.via_er',
};

export interface StatusSectionProps {
  userHasAccess?: boolean;
  inheritedStatus?: InheritedStatusMessageType[];
  cannotDelegateHere?: boolean;
  showDelegationCheckWarning?: boolean;
  showUndelegatedWarning?: boolean;
  undelegatedPackageName?: string;
  isPendingRequest?: boolean;
  cannotRequestRight?: boolean;
  toPartyName?: string;
}

export const StatusSection = ({
  userHasAccess = false,
  inheritedStatus,
  cannotDelegateHere = false,
  showDelegationCheckWarning = false,
  showUndelegatedWarning = false,
  undelegatedPackageName,
  isPendingRequest,
  cannotRequestRight,
  toPartyName,
}: StatusSectionProps) => {
  const { t } = useTranslation();

  // Safe to use if no PartyRepresentationContext is provided
  const partyContext = useContext(PartyRepresentationContext);
  const { getRoleByCode } = useRoleMetadata();
  const fromParty = partyContext?.fromParty;
  const toParty = partyContext?.toParty;

  const formattedUserName = toPartyName ?? formatEntityDisplayName(toParty);

  const formattedFromPartyName = formatEntityDisplayName(fromParty);

  const shouldShowDelegationCheck = !cannotDelegateHere && showDelegationCheckWarning;

  const children: React.ReactNode[] = [];
  if (showUndelegatedWarning) {
    children.push(
      <StatusElement
        key='undelegated'
        triggerIcon={
          <ExclamationmarkTriangleFillIcon
            className={classes.warningIcon}
            aria-hidden='true'
          />
        }
        triggerText={t('status_section.trigger.no_permissions')}
        content={
          <DsParagraph>
            <Trans
              i18nKey='status_section.no_permissions_fulltext'
              values={{ packageName: undelegatedPackageName }}
              components={{ b: <strong /> }}
            />
          </DsParagraph>
        }
      />,
    );
  }
  if (userHasAccess) {
    children.push(
      <StatusElement
        key='has-access'
        triggerIcon={
          <Avatar
            type={getAvatarType(toParty)}
            name={formattedUserName}
            size='md'
          />
        }
        triggerText={t('status_section.trigger.has_access')}
        content={
          <DsParagraph>
            {t('status_section.has_package_message', { user_name: formattedUserName })}
          </DsParagraph>
        }
      />,
    );
  }
  if ((inheritedStatus ?? []).length > 0) {
    // remove duplicates from inheritedStatus. Items are duplicate if type AND via.id are the same
    const uniqueInheritedStatus = Array.from(
      new Map(
        inheritedStatus?.map((item) => [
          `${item.type}|${item.via?.id}|${item.viaRole?.code}`, // composite key
          item,
        ]),
      ).values(),
    );
    children.push(
      <StatusElement
        key='inherited'
        triggerIcon={
          <Buildings3FillIcon
            className={classes.inheritedInfoIcon}
            aria-hidden='true'
          />
        }
        triggerText={t('status_section.trigger.inherited')}
        content={
          <div className={classes.rolePopover}>
            {uniqueInheritedStatus.map((status) => {
              const roleName = status.viaRole
                ? status.viaRole.code === 'agent'
                  ? t('status_section.client_access_role_name')
                  : getRoleByCode(status.viaRole.code)?.name
                : '';
              const formattedViaName = formatEntityDisplayName(status.via);
              const textKey =
                toParty?.id === status.via?.id && toParty?.type === PartyType.Person
                  ? 'status_section.access_status.via_priv'
                  : status.type === InheritedStatusType.ViaRole && roleName
                    ? 'status_section.access_status.via_named_role'
                    : STATUS_TRANSLATION_KEYS[status.type];

              return (
                <DsParagraph key={`${status.type}-${status.via?.id}-${status.viaRole?.code}`}>
                  <Trans
                    i18nKey={textKey}
                    values={{
                      user_name: formattedUserName,
                      via_name: formattedViaName,
                      role_name: roleName,
                    }}
                  />
                </DsParagraph>
              );
            })}
          </div>
        }
      />,
    );
  }
  if (cannotDelegateHere) {
    children.push(
      <StatusElement
        key='cannot-delegate'
        triggerIcon={
          <PadlockLockedFillIcon
            className={classes.lockIcon}
            aria-hidden='true'
          />
        }
        triggerText={t('status_section.trigger.cannot_delegate_here')}
        content={<DsParagraph>{t('status_section.cannot_delegate_here')}</DsParagraph>}
      />,
    );
  }
  if (shouldShowDelegationCheck) {
    children.push(
      <StatusElement
        key='delegation-check'
        triggerIcon={
          <ExclamationmarkTriangleFillIcon
            className={classes.warningIcon}
            aria-hidden='true'
          />
        }
        triggerText={t('status_section.trigger.delegation_check_not_delegable')}
        content={<DsParagraph>{t('status_section.delegation_check_not_delegable')}</DsParagraph>}
      />,
    );
  }
  if (isPendingRequest) {
    children.push(
      <StatusElement
        key='pending-request'
        triggerIcon={
          <HourglassTopFilledIcon
            className={classes.inheritedInfoIcon}
            aria-hidden='true'
          />
        }
        triggerText={t('status_section.trigger.pending_request')}
        content={
          <DsParagraph>
            <Trans
              i18nKey={'delegation_modal.request.pending_request_info'}
              components={{ strong: <strong /> }}
              values={{
                partyName: formattedFromPartyName,
              }}
            />
          </DsParagraph>
        }
      />,
    );
  }
  if (cannotRequestRight) {
    children.push(
      <StatusElement
        key='cannot-request'
        triggerIcon={
          <PadlockLockedFillIcon
            className={classes.lockIcon}
            aria-hidden='true'
          />
        }
        triggerText={t('status_section.trigger.cannot_request_here')}
        content={<DsParagraph>{t('status_section.cannot_request_here')}</DsParagraph>}
      />,
    );
  }

  if (children.length === 0) {
    return null;
  }

  return (
    <div
      className={classes.statusSection}
      aria-live='polite'
    >
      {children}
    </div>
  );
};

interface StatusElementProps {
  triggerIcon: React.ReactNode;
  triggerText: string;
  content: React.ReactNode;
}
const StatusElement = ({ triggerIcon, triggerText, content }: StatusElementProps) => {
  const id = useId();
  return (
    <>
      <Button
        popovertarget={`popover-${id}`}
        variant='subtle'
        data-size='sm'
      >
        {triggerIcon}
        <span>{triggerText}</span>
      </Button>
      <DsPopover
        id={`popover-${id}`}
        data-size='sm'
      >
        {content}
      </DsPopover>
    </>
  );
};

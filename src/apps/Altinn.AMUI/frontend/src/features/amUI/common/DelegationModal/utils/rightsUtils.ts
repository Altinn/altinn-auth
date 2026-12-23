import {
  type DelegationCheckedRight,
  type Right,
} from '@/rtk/features/singleRights/singleRightsApi';

import { type InheritedStatusType } from '../../useInheritedStatus';

type InheritedReason = {
  toParty: string;
  viaParty: string;
  reason: InheritedStatusType;
};

export type ChipRight = {
  rightName: string;
  rightKey: string;
  delegable: boolean;
  checked: boolean;
  delegated: boolean;
  delegationReasons: string[];
  inherited?: boolean;
  inheritedReason?: InheritedReason;
  locked?: boolean;
};

/** The rights of a request that is already handled, shown as they are with nothing to change. */
export type HandledRights = {
  /** Whether the rights were given (the request was approved) or only asked for (it was rejected) */
  outcome: 'given' | 'requested';
  /** The rights to show as chosen. Empty, null or left out means every right of the service */
  rightKeys?: string[] | null;
};

/** What the approver has chosen to give for a request. */
export type ApprovalSelection = {
  rightKeys: string[];
  /** Whether it differs from what was asked for */
  isAdjusted: boolean;
};

/**
 * Compares the checked rights with the rights that were asked for. A request without right keys
 * (empty, null or left out) asks for the whole service, which is every right the approver can give.
 * Rights the one who asks already has are left out of both: they are neither given nor adjusted.
 */
export const getApprovalSelection = (
  rights: ChipRight[],
  requestedRightKeys?: string[] | null,
): ApprovalSelection => {
  const alreadyGiven = rights.filter((r) => r.delegated).map((r) => r.rightKey);
  const rightKeys = rights.filter((r) => r.checked && !r.delegated).map((r) => r.rightKey);
  const requested = (
    requestedRightKeys?.length
      ? requestedRightKeys
      : rights.filter((r) => r.delegable).map((r) => r.rightKey)
  ).filter((key) => !alreadyGiven.includes(key));
  const isAdjusted =
    rightKeys.length !== requested.length || rightKeys.some((key) => !requested.includes(key));
  return { rightKeys, isAdjusted };
};

type MapRightsToChipRightsOptions = {
  isDelegated?: (right: DelegationCheckedRight) => boolean;
  isInherited?: (rightKey: string) => boolean;
  isLocked?: (right: DelegationCheckedRight) => boolean;
  isChecked?: (right: DelegationCheckedRight) => boolean;
  getInheritedReason?: (rightKey: string) => InheritedReason | undefined;
};

export const mapRightsToChipRights = (
  rightsMeta: Right[],
  delegationCheckedRights?: DelegationCheckedRight[],
  {
    isDelegated = () => false,
    isInherited = () => false,
    isLocked,
    isChecked,
    getInheritedReason,
  }: MapRightsToChipRightsOptions = {},
): ChipRight[] => {
  let mappableRights: DelegationCheckedRight[] = [];

  if (delegationCheckedRights) {
    mappableRights = rightsMeta.map((rightMeta) => {
      const matchingCheckedRight = delegationCheckedRights.find(
        (checkedRight) => checkedRight.right.key === rightMeta.key,
      );
      return matchingCheckedRight
        ? { ...matchingCheckedRight, right: rightMeta }
        : { right: rightMeta, result: false, reasonCodes: [] };
    });
  } else {
    mappableRights = rightsMeta.map((rightMeta) => ({
      right: rightMeta,
      result: false,
      reasonCodes: [],
    }));
  }

  const checkedPredicate = isChecked ?? isDelegated;

  return mappableRights.map((right: DelegationCheckedRight) => {
    const delegated = isDelegated(right);
    const inherited = isInherited(right.right.key);
    return {
      rightName: right.right.name,
      rightKey: right.right.key,
      delegable: right.result === true,
      checked: checkedPredicate(right),
      delegated,
      delegationReasons: right.reasonCodes,
      inherited,
      locked: isLocked?.(right),
      inheritedReason:
        inherited && getInheritedReason ? getInheritedReason(right.right.key) : undefined,
    };
  });
};

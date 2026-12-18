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
  /** The rights to show as chosen. Empty or left out means every right of the service */
  rightKeys?: string[];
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

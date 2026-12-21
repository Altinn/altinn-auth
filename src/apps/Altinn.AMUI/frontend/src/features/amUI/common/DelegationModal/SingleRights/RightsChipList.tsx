import React, { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { DsHeading, DsParagraph, ListItem } from '@altinn/altinn-components';
import { CheckmarkCircleIcon } from '@navikt/aksel-icons';

import { useIsMobileOrSmaller } from '@/resources/utils/screensizeUtils';

import type { ChipRight } from '../utils/rightsUtils';

import { RightChips } from './RightChips';
import classes from './RightsChipList.module.css';

export interface RightsChipListProps {
  rights: ChipRight[];
  /*** RightChips edits the list in place, so it needs the setter itself */
  setRights: React.Dispatch<React.SetStateAction<ChipRight[]>>;
  /*** Already translated: the paragraph above the chips */
  description: string;
  /*** Already translated: the summary shown when every action is checked */
  allAccessTitle: string;
  /*** The actions that cannot be passed on, named so the user knows what is missing */
  undelegableActions: string[];
  /*** The actions that are asked for but cannot be passed on. Named apart from the others */
  requestedUndelegableActions?: string[];
  /*** Only worth naming the undelegable actions when something is actually being given */
  showUndelegable?: boolean;
  editable?: boolean;
  /*** Who already has the locked actions, when that is someone else than the user */
  lockedForName?: string;
  isLoading?: boolean;
  /*** Sits under whatever heading the caller rendered above the list */
  undelegableHeadingLevel?: 4 | 5;
}

/**
 * The collapsible summary of a set of actions: how many are checked, and the chips to change them.
 *
 * Shared by the add flows (RightsPicker) and the edit flows (RightsSection), which differ in what
 * they put around it - headings, alerts - but not in the list itself.
 */
export const RightsChipList = ({
  rights,
  setRights,
  description,
  allAccessTitle,
  undelegableActions,
  requestedUndelegableActions = [],
  showUndelegable = true,
  editable,
  lockedForName,
  isLoading,
  undelegableHeadingLevel = 4,
}: RightsChipListProps) => {
  const { t } = useTranslation();
  const isSmall = useIsMobileOrSmaller();
  const [isExpanded, setIsExpanded] = useState(false);

  const checkedCount = rights.filter((r) => r.checked).length;
  const undelegableLists = [
    {
      header: 'delegation_modal.actions.cannot_give_requested_header',
      actions: requestedUndelegableActions,
    },
    {
      header: requestedUndelegableActions.length
        ? 'delegation_modal.actions.cannot_give_other_header'
        : 'delegation_modal.actions.cannot_give_header',
      actions: undelegableActions,
    },
  ].filter(({ actions }) => actions.length > 0);

  return (
    <ListItem
      loading={isLoading}
      icon={CheckmarkCircleIcon}
      collapsible
      size={isSmall ? 'sm' : 'md'}
      title={
        checkedCount === rights.length
          ? allAccessTitle
          : t('delegation_modal.actions.partial_access', {
              count: checkedCount,
              total: rights.length,
            })
      }
      onClick={() => setIsExpanded(!isExpanded)}
      expanded={isExpanded}
      as='button'
      containerAs='div'
      border='solid'
      shadow='none'
    >
      <div className={classes.rightExpandableContent}>
        <DsParagraph>{description}</DsParagraph>
        <div className={classes.rightChips}>
          <RightChips
            rights={rights}
            setRights={setRights}
            editable={editable}
            lockedForName={lockedForName}
          />
        </div>
        {showUndelegable &&
          undelegableLists.map(({ header, actions }) => (
            <div
              key={header}
              className={classes.undelegableSection}
            >
              <DsHeading
                level={undelegableHeadingLevel}
                data-size='2xs'
                className={classes.undelegableHeader}
              >
                {t(header)}
              </DsHeading>
              <div className={classes.undelegableActions}>{actions.join(', ')}</div>
            </div>
          ))}
      </div>
    </ListItem>
  );
};

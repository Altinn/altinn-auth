import type { ReactNode } from 'react';
import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import {
  EnvelopeClosedIcon,
  FilesIcon,
  FolderIcon,
  PackageIcon,
  ShieldLockIcon,
} from '@navikt/aksel-icons';

import { PartyType } from '@/dataObjects/dtos/Party';
import { useGetUserDelegationsQuery } from '@/rtk/features/accessPackageApi';
import { isGuardianshipUrn } from '@/resources/utils';
import { useTabState } from '@/resources/hooks';

import { AmTabs } from '../AmTabs/AmTabs';
import { usePartyRepresentation } from '../PartyRepresentationContext/PartyRepresentationContext';
import { RolesRemovedAlert } from '../RoleList/RolesRemovedAlert';

import classes from './RightsTabs.module.css';

interface RightsTabsProps {
  tabBadge?: {
    accessPackages: number;
    services: number;
    instances?: number;
    roles: number;
    guardianships: number;
  };
  packagesPanel: ReactNode;
  singleRightsPanel: ReactNode;
  instancesPanel?: ReactNode;
  roleAssignmentsPanel: ReactNode;
  guardianshipsPanel?: ReactNode;
  tabProps?: Partial<React.ComponentProps<typeof AmTabs.Tab>>;
  /**
   * Query parameters the panels keep their search and filters in (e.g. `search`, `org`). They are
   * cleared on a tab change, like the panels' own search state.
   */
  urlParams?: readonly string[];
}

export const RightsTabs = ({
  tabBadge,
  packagesPanel,
  singleRightsPanel,
  instancesPanel,
  roleAssignmentsPanel,
  guardianshipsPanel,
  tabProps,
  urlParams,
}: RightsTabsProps) => {
  const { t } = useTranslation();

  const { toParty, fromParty, actingParty } = usePartyRepresentation();

  const { data: activeDelegations } = useGetUserDelegationsQuery(
    {
      from: fromParty?.id ?? '',
      to: toParty?.id ?? '',
      party: actingParty?.id ?? '',
    },
    {
      skip: (!toParty?.id && !fromParty?.id) || !actingParty?.id,
    },
  );

  const hasGuardianPermission = Object.values(activeDelegations ?? {})
    .flat()
    .filter((item) => isGuardianshipUrn(item.package.urn))
    .some((item) => item.permissions.some((perm) => perm.from.id === fromParty?.id));

  const showGuardianshipsTab =
    guardianshipsPanel && fromParty?.type === PartyType.Person && hasGuardianPermission;
  const availableTabs = useMemo(
    () => [
      'packages',
      ...(singleRightsPanel ? ['singleRights'] : []),
      ...(instancesPanel ? ['instances'] : []),
      ...(roleAssignmentsPanel ? ['roleAssignments'] : []),
      ...(showGuardianshipsTab ? ['guardianships'] : []),
    ],
    [singleRightsPanel, instancesPanel, roleAssignmentsPanel, showGuardianshipsTab],
  );

  const [chosenTab, setChosenTab] = useTabState({
    tabs: availableTabs,
    defaultTab: 'packages',
    resetParams: urlParams,
  });
  // Only the active panel is mounted (DsTabs.Panel would otherwise keep hidden panels mounted), so a
  // tab's search and service owner filter start empty each time it is opened, and panels never read
  // each other's search from the URL.
  const renderPanel = (tab: string, panel: ReactNode) => (chosenTab === tab ? panel : null);

  return (
    <AmTabs
      value={chosenTab}
      onChange={setChosenTab}
    >
      <AmTabs.List>
        <AmTabs.Tab
          {...tabProps}
          value='packages'
          label={t('user_rights_page.access_packages_title')}
          icon={<PackageIcon aria-hidden='true' />}
          badge={tabBadge?.accessPackages}
        />
        {singleRightsPanel && (
          <AmTabs.Tab
            {...tabProps}
            value='singleRights'
            label={t('user_rights_page.single_rights_title')}
            icon={<FilesIcon aria-hidden='true' />}
            badge={tabBadge?.services}
          />
        )}
        {instancesPanel && (
          <AmTabs.Tab
            {...tabProps}
            value='instances'
            label={t('user_rights_page.instances_title')}
            icon={<EnvelopeClosedIcon aria-hidden='true' />}
            badge={tabBadge?.instances}
          />
        )}
        {roleAssignmentsPanel && (
          <AmTabs.Tab
            {...tabProps}
            value='roleAssignments'
            label={t('user_rights_page.roles_title')}
            icon={<FolderIcon aria-hidden='true' />}
            badge={tabBadge?.roles}
          />
        )}
        {showGuardianshipsTab && (
          <AmTabs.Tab
            {...tabProps}
            value='guardianships'
            label={t('user_rights_page.guardianships_title')}
            icon={<ShieldLockIcon aria-hidden='true' />}
            badge={tabBadge?.guardianships}
          />
        )}
      </AmTabs.List>
      <AmTabs.Panel
        className={classes.tabContent}
        value='packages'
      >
        <div className={classes.innerTabContent}>{renderPanel('packages', packagesPanel)}</div>
      </AmTabs.Panel>
      {singleRightsPanel && (
        <AmTabs.Panel
          className={classes.tabContent}
          value='singleRights'
        >
          <div className={classes.innerTabContent}>
            {renderPanel('singleRights', singleRightsPanel)}
          </div>
        </AmTabs.Panel>
      )}
      {instancesPanel && (
        <AmTabs.Panel
          className={classes.tabContent}
          value='instances'
        >
          <div className={classes.innerTabContent}>{renderPanel('instances', instancesPanel)}</div>
        </AmTabs.Panel>
      )}
      {roleAssignmentsPanel && (
        <AmTabs.Panel
          className={classes.tabContent}
          value='roleAssignments'
        >
          <div className={classes.innerTabContent}>
            {window.featureFlags?.showRolesRemovedAlert ? (
              <RolesRemovedAlert />
            ) : (
              renderPanel('roleAssignments', roleAssignmentsPanel)
            )}
          </div>
        </AmTabs.Panel>
      )}
      {showGuardianshipsTab && (
        <AmTabs.Panel
          className={classes.tabContent}
          value='guardianships'
        >
          <div className={classes.innerTabContent}>
            {renderPanel('guardianships', guardianshipsPanel)}
          </div>
        </AmTabs.Panel>
      )}
    </AmTabs>
  );
};

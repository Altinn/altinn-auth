import React, { type ComponentProps, type JSX } from 'react';
import { type MenuItemProps } from '@altinn/altinn-components';
import {
  PersonGroupIcon,
  TenancyIcon,
  PadlockUnlockedIcon,
  HandshakeIcon,
  CogIcon,
  BellDotIcon,
  PadlockLockedFillIcon,
  KeyVerticalIcon,
  ExternalLinkIcon,
  DatabaseIcon,
  FileTextIcon,
  TrendDownIcon,
} from '@navikt/aksel-icons';
import i18next, { t } from 'i18next';
import { Link } from 'react-router';

import ApiIcon from '@/assets/Api.svg?react';
import { amUIPath, ConsentPath, SystemUserPath } from '@/routes/paths';
import { getAltinnStartPageUrl } from '@/resources/utils/pathUtils';

const getMenuLinkAs = (
  props: ComponentProps<typeof Link>,
  toUrl: string,
  newTab?: boolean,
): JSX.Element => {
  return (
    <Link
      {...props}
      to={toUrl}
      target={newTab ? '_blank' : '_self'}
    />
  );
};

export const getHeadingMenuItem = (pathname?: string, isLoading = false): MenuItemProps => {
  return {
    id: '1',
    groupId: '11',
    icon: PadlockLockedFillIcon,
    variant: 'tinted',
    size: 'lg',
    loading: isLoading,
    title: t('sidebar.access_management'),
    selected: pathname === '/',
    as: (props: ComponentProps<typeof Link>) => getMenuLinkAs(props, '/'),
  };
};

export const getYourRightsMenuItem = (
  userUuid: string,
  userName: string,
  pathname?: string,
  isLoading = false,
): MenuItemProps => {
  return {
    groupId: '12',
    id: '2.0',
    size: 'md',
    loading: isLoading,
    title: t('sidebar.your_rights'),
    selected: pathname?.includes(`/${amUIPath.Users}/${userUuid}`),
    icon: { name: userName, type: 'person' },
    as: (props: ComponentProps<typeof Link>) =>
      getMenuLinkAs(props, `/${amUIPath.Users}/${userUuid}?returnTo=${pathname ?? ''}`),
  };
};

export const getYourClientsMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '14',
    id: 'your-clients',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.your_clients'),
    selected: pathname?.includes(`/${amUIPath.MyClients}`),
    icon: isSmall ? DatabaseIcon : { svgElement: DatabaseIcon, theme: 'default' },
    as: (props: ComponentProps<typeof Link>) => getMenuLinkAs(props, `/${amUIPath.MyClients}`),
  };
};

export const getUsersMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '12',
    id: '2',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.users'),
    selected: pathname?.includes(`/${amUIPath.Users}`),
    icon: isSmall ? PersonGroupIcon : { svgElement: PersonGroupIcon, theme: 'default' },
    as: (props: ComponentProps<typeof Link>) => getMenuLinkAs(props, `/${amUIPath.Users}`),
  };
};

export const getPoaOverviewMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '12',
    id: '2.1',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.poa_overview'),
    icon: isSmall ? KeyVerticalIcon : { svgElement: KeyVerticalIcon, theme: 'default' },
    selected: pathname?.includes(`/${amUIPath.PoaOverview}`),
    as: (props: ComponentProps<typeof Link>) => getMenuLinkAs(props, `/${amUIPath.PoaOverview}`),
  };
};

export const getReporteesMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '14',
    id: '4',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.reportees'),
    selected: pathname?.includes(`/${amUIPath.Reportees}`),
    icon: isSmall ? PadlockUnlockedIcon : { svgElement: PadlockUnlockedIcon, theme: 'default' },
    as: (props: ComponentProps<typeof Link>) => getMenuLinkAs(props, `/${amUIPath.Reportees}`),
  };
};

export const getConsentMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '14',
    id: '4.1',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.consent'),
    icon: isSmall ? HandshakeIcon : { svgElement: HandshakeIcon, theme: 'default' },
    selected: pathname?.includes(`/${ConsentPath.Consent}`),
    as: (props: ComponentProps<typeof Link>) =>
      getMenuLinkAs(props, `/${ConsentPath.Consent}/${ConsentPath.Active}`),
  };
};

export const getSystemUserMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '16',
    id: '6',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.systemaccess'),
    icon: isSmall ? TenancyIcon : { svgElement: TenancyIcon, theme: 'default' },
    selected: pathname?.includes(`/${SystemUserPath.SystemUser}`),
    as: (props: ComponentProps<typeof Link>) =>
      getMenuLinkAs(props, `/${SystemUserPath.SystemUser}/${SystemUserPath.Overview}`),
  };
};

export const getClientAdministrationMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '14',
    id: 'client-admin',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.client_administration'),
    icon: isSmall ? DatabaseIcon : { svgElement: DatabaseIcon, theme: 'default' },
    selected: pathname?.includes(`/${amUIPath.ClientAdministration}`),
    as: (props: ComponentProps<typeof Link>) =>
      getMenuLinkAs(props, `/${amUIPath.ClientAdministration}`),
  };
};

export const getSettingsMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '17',
    id: 'settings',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.settings'),
    selected: pathname?.includes(`/${amUIPath.Settings}`),
    icon: isSmall ? CogIcon : { svgElement: CogIcon, theme: 'default' },
    as: (props: ComponentProps<typeof Link>) => getMenuLinkAs(props, `/${amUIPath.Settings}`),
  };
};

export const getRequestsMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '12',
    id: '2.2',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.requests'),
    selected: pathname?.includes(`/${amUIPath.Requests}`),
    icon: isSmall ? BellDotIcon : { svgElement: BellDotIcon, theme: 'default' },
    as: (props: ComponentProps<typeof Link>) => getMenuLinkAs(props, `/${amUIPath.Requests}`),
  };
};

export const getMaskinportenMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '14',
    id: 'maskinporten',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.maskinporten'),
    selected: pathname?.includes(`/${amUIPath.Maskinporten}`),
    icon: isSmall ? ApiIcon : { svgElement: ApiIcon, theme: 'default' },
    as: (props: ComponentProps<typeof Link>) => getMenuLinkAs(props, `/${amUIPath.Maskinporten}`),
  };
};

export const getActivityLogMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '18',
    id: 'activity-log',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.activity_log'),
    selected: pathname?.includes(`/${amUIPath.ActivityLog}`),
    icon: isSmall ? FileTextIcon : { svgElement: FileTextIcon, theme: 'default' },
    as: (props: ComponentProps<typeof Link>) => getMenuLinkAs(props, `/${amUIPath.ActivityLog}`),
  };
};

export const getBankruptcyEstateAdministrationMenuItem = (
  pathname?: string,
  isLoading = false,
  isSmall = false,
): MenuItemProps => {
  return {
    groupId: '14',
    id: 'bankruptcy-estate-admin',
    size: 'md',
    loading: isLoading,
    variant: isSmall ? 'default' : 'tinted',
    title: t('sidebar.bankruptcy_estate_administration'),
    icon: isSmall ? TrendDownIcon : { svgElement: TrendDownIcon, theme: 'default' },
    selected: pathname?.includes(`/${amUIPath.BankruptcyEstateAdministration}`),
    as: (props: ComponentProps<typeof Link>) =>
      getMenuLinkAs(props, `/${amUIPath.BankruptcyEstateAdministration}`),
  };
};

export const getShortcutsMenuItem = (pathname?: string, isLoading = false): MenuItemProps[] => {
  const infoPortalUrl = getAltinnStartPageUrl(i18next.language);
  const helpPageUrl = infoPortalUrl + 'hjelp/ny-tilgangsstyring/';
  const items: MenuItemProps[] = [
    {
      groupId: 'shortcuts',
      id: 'beta-about',
      size: 'sm',
      loading: isLoading,
      variant: 'tinted',
      title: t('header.help_pages'),
      icon: ExternalLinkIcon,
      selected: false,
      as: (props: ComponentProps<typeof Link>) => getMenuLinkAs(props, helpPageUrl, true),
    },
  ];
  return items;
};

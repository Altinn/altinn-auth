import {
  type MenuItemProps,
  type GlobalMenuProps,
  type MenuItemGroups,
  type MenuProps,
} from '@altinn/altinn-components';
import {
  InboxFillIcon,
  PersonCircleIcon,
  PadlockLockedFillIcon,
  MenuGridIcon,
  Buildings2Icon,
  ChatExclamationmarkIcon,
  MagnifyingGlassIcon,
  HeartIcon,
  BellIcon,
  BookmarkIcon,
} from '@navikt/aksel-icons';
import { useTranslation } from 'react-i18next';
import { Link, useLocation } from 'react-router';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import { useGetUserProfileQuery } from '@/rtk/features/userInfoApi';
import { getAfUrl, getInfoPortalLink, getLogoutUrl } from '@/resources/utils/pathUtils';

import { useSidebarItems } from './useSidebarItems';

// Profile pages live in Arbeidsflate (AF), same as the inbox
const afProfilePaths = {
  profile: 'profile',
  parties: 'profile/parties',
  notifications: 'profile/notifications',
  savedSearches: 'profile/saved-searches',
};

export const useGlobalMenu = ({
  hideSidebarItems = false,
  hasOnlySelfParty = false,
}: {
  hideSidebarItems?: boolean;
  /** The user has no other parties than themselves; AF hides the party related profile pages in that case */
  hasOnlySelfParty?: boolean;
} = {}) => {
  const { t, i18n } = useTranslation();
  const { pathname } = useLocation();

  const { data: userinfo } = useGetUserProfileQuery();

  const { sidebarItems } = useSidebarItems({ isSmall: true });

  const getAfLinkUrl = (path: keyof typeof afProfilePaths) =>
    `${getAfUrl()}${afProfilePaths[path]}`;

  const accessManagementItem: MenuItemProps = {
    groupId: 'apps',
    icon: PadlockLockedFillIcon,
    id: 'access_management',
    size: 'lg',
    title: t('header.access_management'),
    selected: true,
    as: (props) => (
      <Link
        to={'/'}
        {...props}
      />
    ),
  };

  // On mobile the access management pages are nested under the "Tilgangsstyring" card.

  const nestedSidebarItems: MenuItemProps[] = sidebarItems.map((item) => ({
    ...item,
    groupId: 'access-management',
  }));
  const mobileAccessManagementItem: MenuItemProps = {
    ...accessManagementItem,
    selected: pathname === '/',
    expanded: true,
    items: nestedSidebarItems,
  };

  // Primary items are shown as cards in the GlobalMenu (size 'lg')
  const getAppItems = (accessManagement: MenuItemProps): MenuItemProps[] => [
    {
      groupId: 'apps',
      icon: InboxFillIcon,
      id: 'inbox',
      size: 'lg',
      title: t('header.inbox'),
      href: getAfUrl(),
    },
    accessManagement,
    {
      groupId: 'apps',
      icon: MenuGridIcon,
      id: 'all_forms',
      size: 'lg',
      title: t('header.all_forms'),
      href: getInfoPortalLink('formsOverview', i18n.language),
    },
    {
      groupId: 'apps',
      icon: MagnifyingGlassIcon,
      id: 'search',
      size: 'lg',
      title: t('header.search'),
      href: getInfoPortalLink('search', i18n.language),
    },
  ];

  let multiplePartiesMenuItems: MenuItemProps[] = [];
  if (!hasOnlySelfParty) {
    multiplePartiesMenuItems = [
      {
        groupId: 'profile',
        icon: HeartIcon,
        id: 'profile_parties',
        size: 'sm',
        title: t('header.profile_parties'),
        href: getAfLinkUrl('parties'),
      },
      {
        groupId: 'profile',
        icon: BellIcon,
        id: 'profile_notifications',
        size: 'sm',
        title: t('header.profile_notifications'),
        href: getAfLinkUrl('notifications'),
      },
    ] satisfies MenuItemProps[];
  }

  const profileItems: MenuItemProps[] = [
    {
      groupId: 'profile',
      icon: PersonCircleIcon,
      id: 'profile',
      size: 'sm',
      title: t('header.profile'),
      href: getAfLinkUrl('profile'),
    },
    ...multiplePartiesMenuItems,
    {
      groupId: 'profile',
      icon: BookmarkIcon,
      id: 'saved_searches',
      size: 'sm',
      title: t('header.saved_searches'),
      href: getAfLinkUrl('savedSearches'),
    },
  ];

  const helpItems: MenuItemProps[] = [
    {
      id: 'starte-og-drive',
      groupId: 'help',
      icon: Buildings2Icon,
      title: t('header.start_business'),
      size: 'sm',
      href: getInfoPortalLink('startNewBusiness', i18n.language),
    },
    {
      id: 'trenger-du-hjelp',
      groupId: 'help',
      icon: ChatExclamationmarkIcon,
      title: t('header.help'),
      size: 'sm',
      href: getInfoPortalLink('help', i18n.language),
    },
  ];

  const desktopItems: MenuItemProps[] = [
    ...getAppItems(accessManagementItem),
    ...profileItems,
    ...helpItems,
  ];

  const mobileItems: MenuItemProps[] = [
    ...getAppItems(hideSidebarItems ? accessManagementItem : mobileAccessManagementItem),
    ...profileItems,
    ...helpItems,
  ];

  const globalMenu: GlobalMenuProps = {
    logoutButton: {
      label: t('header.log_out'),
      onClick: () => {
        const logoutUrl = getLogoutUrl();
        window.location.assign(logoutUrl);
      },
    },

    menuLabel: t('header.menu-label'),
    backLabel: t('header.back-label'),
    changeLabel: t('header.change-label'),
  };

  const groups: MenuItemGroups = {
    apps: {},
    'access-management': { divider: false },
    profile: {
      divider: false,
      title: t('header.logged_in_as_name', {
        name: formatEntityDisplayName(userinfo?.party, true),
      }),
    },
    help: { divider: true },
  };

  const desktopMenu: MenuProps = {
    id: 'global-menu',
    items: desktopItems,
    groups,
  };

  const mobileMenu: MenuProps = {
    id: 'global-menu',
    items: mobileItems,
    groups,
  };

  const menuGroups: MenuItemGroups = {
    shortcuts: {
      divider: false,
      title: t('header.shortcuts'),
    },
    global: {
      divider: false,
    },
  };

  return { globalMenu, desktopMenu, mobileMenu, menuGroups };
};

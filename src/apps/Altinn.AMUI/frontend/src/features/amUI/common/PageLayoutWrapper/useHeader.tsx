import type { AccountSelectorProps, GlobalHeaderProps } from '@altinn/altinn-components';
import { useAccountSelector } from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';
import { useEffect, useState } from 'react';

import {
  useGetReporteeQuery,
  useGetUserProfileQuery,
  useGetReporteeListForAuthorizedUserQuery,
  useGetFavoriteActorUuidsQuery,
  useAddFavoriteActorUuidMutation,
  useRemoveFavoriteActorUuidMutation,
  useUpdateShowDeletedMutation,
} from '@/rtk/features/userInfoApi';
import { getAltinnStartPageUrl } from '@/resources/utils/pathUtils';
import { useUpdateSelectedLanguageMutation } from '@/rtk/features/settingsApi';
import { useLanguageCode } from '@/resources/hooks/useLanguageCode';
import {
  redirectToChangeReporteeAndRedirect,
  getDefaultChangeReporteeRedirectTarget,
} from '@/resources/utils/changeReporteeUtils';

import { useGlobalMenu } from './useGlobalMenu';

export const handleSelectAccount = (
  accountUuid: string,
  goTo = getDefaultChangeReporteeRedirectTarget(),
) => {
  redirectToChangeReporteeAndRedirect(accountUuid, goTo);
};

export const useHeader = ({
  openAccountMenu = false,
  hideAccountSelector = false,
  hideSidebarItems = false,
}: {
  openAccountMenu?: boolean;
  hideAccountSelector?: boolean;
  hideSidebarItems?: boolean;
}) => {
  const { t, i18n } = useTranslation();
  const [shouldOpenAccountMenu, setShouldOpenAccountMenu] = useState<boolean>(openAccountMenu);
  const [shouldShowDeletedUnits, setShouldShowDeletedUnits] = useState<boolean | undefined>(
    undefined,
  );

  const { data: reportee, isLoading: isLoadingReportee } = useGetReporteeQuery();
  const { data: userProfile, isLoading: isLoadingUserProfile } = useGetUserProfileQuery();
  const { data: reporteeList, isLoading: isLoadingReporteeList } =
    useGetReporteeListForAuthorizedUserQuery(undefined, { skip: hideAccountSelector });
  const { data: favoriteAccountUuids, isLoading: isLoadingFavoriteAccounts } =
    useGetFavoriteActorUuidsQuery();
  const [addFavoriteActorUuid] = useAddFavoriteActorUuidMutation();
  const [removeFavoriteActorUuid] = useRemoveFavoriteActorUuidMutation();
  const [updateShowDeleted] = useUpdateShowDeletedMutation();

  const hasOnlySelfParty =
    reporteeList?.length === 1 && reporteeList[0].partyUuid === userProfile?.uuid;
  const { globalMenu, desktopMenu, mobileMenu } = useGlobalMenu({
    hideSidebarItems,
    hasOnlySelfParty,
  });
  const [updateSelectedLanguage] = useUpdateSelectedLanguageMutation();

  useEffect(() => {
    if (openAccountMenu) {
      setShouldOpenAccountMenu(true);
    }
  }, [openAccountMenu]);

  useEffect(() => {
    if (!isLoadingReporteeList && reporteeList && reporteeList.length === 1) {
      setShouldOpenAccountMenu(false);
    } else if (
      !isLoadingUserProfile &&
      userProfile?.profileSettingPreference?.preselectedPartyUuid &&
      userProfile?.profileSettingPreference?.preselectedPartyUuid.length > 0
    ) {
      setShouldOpenAccountMenu(false);
    }
  }, [isLoadingReporteeList, reporteeList, isLoadingUserProfile, userProfile]);

  const onChangeLocale = (newLocale: string) => {
    void i18n.changeLanguage(newLocale);
    document.cookie = `selectedLanguage=${newLocale}; path=/; SameSite=Strict`;
    void updateSelectedLanguage(newLocale);
  };

  // TODO: Add optimistic updates and error handling
  const onToggleFavorite = (accountId: string) => {
    if (favoriteAccountUuids?.includes(accountId)) {
      void removeFavoriteActorUuid(accountId);
    } else {
      void addFavoriteActorUuid(accountId);
    }
  };

  const onShowDeletedUnitsChange = (shouldShowDeleted: boolean) => {
    void updateShowDeleted(shouldShowDeleted)
      .unwrap()
      .then((response) => {
        setShouldShowDeletedUnits(response.shouldShowDeletedEntities);
      });
  };

  // A value toggled in this session takes precedence over the stored profile preference
  const showDeletedUnits =
    shouldShowDeletedUnits ?? userProfile?.profileSettingPreference?.shouldShowDeletedEntities;

  const languageCode = useLanguageCode();

  useEffect(() => {
    document.documentElement.lang = languageCode;
  }, [languageCode]);

  // For new header
  const accountSelectorData = useAccountSelector({
    languageCode: languageCode,
    partyListDTO: reporteeList ?? [],
    favoriteAccountUuids: favoriteAccountUuids ?? [],
    currentAccountUuid: reportee?.id,
    selfAccountUuid: userProfile?.uuid,
    virtualized: reporteeList && reporteeList.length > 20,
    isLoading:
      !reporteeList ||
      isLoadingReporteeList ||
      isLoadingReportee ||
      isLoadingUserProfile ||
      isLoadingFavoriteAccounts ||
      hideAccountSelector,
    showDeletedUnits: showDeletedUnits,

    onToggleFavorite: onToggleFavorite,
    onShowDeletedUnitsChange: onShowDeletedUnitsChange,

    onSelectAccount: (accountId: string) => {
      if (accountId !== reportee?.id) {
        handleSelectAccount(accountId);
      } else if (shouldOpenAccountMenu) {
        // Forced selection renders as main content; reload for an accessible layout transition
        window.location.reload();
      } else {
        setShouldOpenAccountMenu(false);
      }
    },
  });

  const accountSelector: AccountSelectorProps = {
    ...accountSelectorData,
  };

  const header: GlobalHeaderProps = {
    locale: {
      title: t('header.locale_title'),
      options: [
        { label: 'Bokmål', value: 'no_nb', checked: i18n.language === 'no_nb' },
        { label: 'Nynorsk', value: 'no_nn', checked: i18n.language === 'no_nn' },
        { label: 'English', value: 'en', checked: i18n.language === 'en' },
      ],
      onSelect: onChangeLocale,
    },
    logo: { href: getAltinnStartPageUrl(i18n.language) },
    globalMenu: globalMenu,
    desktopMenu: desktopMenu,
    mobileMenu: mobileMenu,
    accountSelector: accountSelector,
  };
  return { header, languageCode, accountSelectionAsMain: shouldOpenAccountMenu };
};

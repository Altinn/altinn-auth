import React from 'react';
import {
  Layout,
  RootProvider,
  Snackbar,
  SnackbarProvider,
  useConsent,
} from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';

import { useGetReporteeQuery } from '@/rtk/features/userInfoApi';
import { getPartyColor } from '@/resources/utils/reporteeUtils';

import { AlertTopBanner, isAlertTopBannerActive } from '../AlertTopBanner';

import { useGlobalMenu } from './useGlobalMenu';
import { useFooter } from './useFooter';
import { useHeader } from './useHeader';
import { useSidebarItems } from './useSidebarItems';
import { NavigationFocus } from './NavigationFocus';

interface PageLayoutWrapperProps {
  openAccountMenu?: boolean;
  hideSidebar?: boolean;
  children?: React.ReactNode;
}

export const PageLayoutWrapper = ({
  openAccountMenu = false,
  hideSidebar = false,
  children,
}: PageLayoutWrapperProps): React.ReactNode => {
  const { t } = useTranslation();
  const { data: reportee } = useGetReporteeQuery();

  const { menuGroups } = useGlobalMenu();
  const { isAnswered, acceptAll, rejectAll } = useConsent();

  const { header, languageCode, accountSelectionAsMain } = useHeader({
    openAccountMenu,
    hideSidebarItems: hideSidebar,
  });
  const footer = useFooter();
  const { sidebarItems, shortcutsMenuItem } = useSidebarItems({ isSmall: false });

  return (
    <RootProvider languageCode={languageCode}>
      <NavigationFocus />
      <SnackbarProvider>
        <Layout
          color={reportee ? getPartyColor(reportee) : 'neutral'}
          theme='subtle'
          header={header}
          accountSelectionAsMain={accountSelectionAsMain}
          // The info banner is taken down while the alert about the roles being phased out is shown.
          banner={
            isAlertTopBannerActive()
              ? undefined
              : {
                  title: t('info_banner.info'),
                  link: {
                    label: t('info_banner.link'),
                    href: getBannerLink(languageCode),
                  },
                  color: 'warning',
                }
          }
          skipLink={{
            href: '#main-content',
            color: 'inherit',
            size: 'xs',
            children: t('common.skiplink'),
          }}
          sidebar={
            hideSidebar
              ? undefined
              : {
                  menu: {
                    groups: menuGroups,
                    items: [...sidebarItems, ...shortcutsMenuItem],
                  },
                }
          }
          content={{
            color: reportee ? getPartyColor(reportee) : 'neutral',
          }}
          footer={footer}
          cookieBanner={
            window.featureFlags?.enableSkyra !== true || isAnswered
              ? undefined
              : { onAccept: acceptAll, onReject: rejectAll }
          }
        >
          <div>
            <AlertTopBanner />
            {children}
          </div>
        </Layout>
        <Snackbar />
      </SnackbarProvider>
    </RootProvider>
  );
};

const getBannerLink = (languageCode: string) => {
  switch (languageCode) {
    case 'en':
      return 'https://info.altinn.no/en/news/altinn-roles-are-being-phased-out-by-the-new-year-make-sure-the-right-people-have-authorisation/';
    case 'nn':
      return 'https://info.altinn.no/nn/nyheiter/altinn-rollene-blir-fasa-ut-innan-nyttaar-sjekk-at-rette-personar-har-fullmakt/';
    default:
      return 'https://info.altinn.no/nyheter/altinn-rollene-fases-ut-innen-nyttaar-sjekk-at-rette-personer-har-fullmakt/';
  }
};

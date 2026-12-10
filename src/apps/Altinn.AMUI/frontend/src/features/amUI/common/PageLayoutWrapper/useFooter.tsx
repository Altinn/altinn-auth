import { type MenuItemProps, useConsent } from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';

import { getInfoPortalLink } from '@/resources/utils/pathUtils';

export const useFooter = () => {
  const { t, i18n } = useTranslation();
  const { clear } = useConsent();
  const footerLinks = [
    { href: getInfoPortalLink('help', i18n.language), resourceId: 'footer.help' },
    { href: getInfoPortalLink('aboutAltinn', i18n.language), resourceId: 'footer.about_altinn' },
    {
      href: getInfoPortalLink('serviceAnnouncements', i18n.language),
      resourceId: 'footer.service_announcement',
    },
    { href: getInfoPortalLink('privacy', i18n.language), resourceId: 'footer.privacy_policy' },
    { href: getInfoPortalLink('accessibility', i18n.language), resourceId: 'footer.accessibility' },
  ];

  const footer = {
    address: t('common.digdir') + ',',
    address2: t('footer.digdir_address'),
    menu: {
      items: [
        ...footerLinks.map((link) => ({
          href: link.href,
          id: link.resourceId,
          title: t(link.resourceId),
        })),
        // Deletes the consent cookie so the banner comes back and the user can answer again.
        ...(window.featureFlags?.enableSkyra === true
          ? [
              {
                id: 'footer.cookies',
                title: t('footer.cookies'),
                as: 'button' as MenuItemProps['as'],
                onClick: () => {
                  clear();
                  window.scrollTo({ top: 0, behavior: 'instant' });
                },
              },
            ]
          : []),
      ],
    },
  };

  return footer;
};

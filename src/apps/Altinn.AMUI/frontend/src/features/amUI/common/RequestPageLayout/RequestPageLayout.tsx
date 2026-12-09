import React from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import cn from 'classnames';
import { DsAlert, DsButton, DsSpinner, Layout, RootProvider } from '@altinn/altinn-components';
import { ArrowLeftIcon } from '@navikt/aksel-icons';

import { useRedirectToRequestParty } from '@/resources/hooks/useRedirectToRequestParty';
import { useLanguageCode } from '@/resources/hooks/useLanguageCode';
import { isSamePartyUuid } from '@/resources/utils/changeReporteeUtils';

import { useHeader } from '../PageLayoutWrapper/useHeader';
import { NavigationFocus } from '../PageLayoutWrapper/NavigationFocus';

import classes from './RequestPageLayout.module.css';

interface RequestPageLayoutProps {
  account: { name: string; color: 'person' | 'company' };
  isLoading: boolean;
  /**
   * The party the request belongs to. When it differs from the active reportee,
   * the user is redirected to switch reportee before the page is shown.
   */
  requestPartyUuid?: string;
  /**
   * By default the user is redirected to switch active party to the request party
   * before the page is shown. Set to true when the page doesn't act on behalf of the
   * active party and only needs the request party for display (e.g. in the header).
   */
  skipPartyRedirect?: boolean;
  error?: React.ReactNode;
  heading?: React.ReactNode;
  body?: React.ReactNode;
  footer?: React.ReactNode;
}

export const RequestPageLayout = ({
  account,
  isLoading,
  requestPartyUuid,
  skipPartyRedirect,
  error,
  heading,
  body,
  footer,
}: RequestPageLayoutProps) => {
  const { t } = useTranslation();

  const [searchParams] = useSearchParams();
  const backToPage = searchParams.get('backtopage');

  const languageCode = useLanguageCode();

  // With skipPartyRedirect the hook gets no party, so it never redirects and reports no mismatch.
  const { partyUuid, hasPartySwitchFailed } = useRedirectToRequestParty(
    !skipPartyRedirect ? requestPartyUuid : undefined,
  );
  // If the switch was attempted but didn't take effect, show an error instead of the
  // request, so it is never shown or acted on for the wrong party.
  const pageError = hasPartySwitchFailed ? (
    <DsAlert data-color='danger'>{t('common.change_party_failed')}</DsAlert>
  ) : (
    error
  );
  // Request content is only shown once the active party is confirmed to be the request party.
  const isPartyConfirmed = !!skipPartyRedirect || isSamePartyUuid(requestPartyUuid, partyUuid);
  const hasContent = !!heading && !!body;
  const showLoading = isLoading || (!pageError && hasContent && !isPartyConfirmed);

  const { header } = useHeader({
    openAccountMenu: false,
    hideSidebarItems: true,
  });

  let accountSelector = header.accountSelector;
  if (skipPartyRedirect) {
    const currentAccount =
      header.accountSelector?.accountMenu?.items.find((item) =>
        isSamePartyUuid(item.id, requestPartyUuid),
      ) ?? header.accountSelector?.accountMenu.currentAccount;

    accountSelector = {
      ...header.accountSelector,
      accountMenu: {
        ...header.accountSelector?.accountMenu,
        items: header.accountSelector?.accountMenu?.items ?? [],
        currentAccount: currentAccount,
      },
    };
  }

  return (
    <RootProvider languageCode={languageCode}>
      <NavigationFocus />
      <Layout
        color={account.color}
        theme='subtle'
        header={{
          ...header,
          disableAccountSelection: true,
          accountSelector: accountSelector,
          desktopMenu: {
            ...header.desktopMenu,
            items: [{ groupId: 'profile', hidden: true }],
          },
          mobileMenu: {
            ...header.mobileMenu,
            items: [{ groupId: 'profile', hidden: true }],
          },
          globalMenu: {
            ...header.globalMenu,
            logoutButton: undefined,
          },
        }}
        skipLink={{
          href: '#main-content',
          color: 'inherit',
          size: 'xs',
          children: t('common.skiplink'),
        }}
        content={{ color: account.color }}
      >
        {showLoading && <LoadingState />}
        {!showLoading && pageError && <div className={classes.centerBlock}>{pageError}</div>}
        {!showLoading && !hasPartySwitchFailed && isPartyConfirmed && hasContent && (
          <div className={classes.centerBlock}>
            {backToPage && (
              <DsButton
                variant='tertiary'
                data-color='neutral'
                data-size='sm'
                className={classes.backButton}
                asChild
              >
                <Link to={backToPage}>
                  <ArrowLeftIcon aria-hidden='true' />
                  {t('common.back')}
                </Link>
              </DsButton>
            )}
            <div className={cn(classes.requestBlock, classes.headerBlock)}>{heading}</div>
            <div className={classes.requestBlock}>{body}</div>
            {footer}
          </div>
        )}
      </Layout>
    </RootProvider>
  );
};

const LoadingState = () => {
  const { t } = useTranslation();
  return (
    <div className={classes.centerBlock}>
      <DsSpinner
        aria-label={t('draft_request_page.loading_request')}
        data-size='lg'
      />
    </div>
  );
};

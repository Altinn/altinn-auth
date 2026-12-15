import React from 'react';
import { useTranslation } from 'react-i18next';
import { DsAlert } from '@altinn/altinn-components';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import { getCookie } from '@/resources/Cookie/CookieMethods';
import { useGetIsAdminQuery, useGetReporteeQuery } from '@/rtk/features/userInfoApi';
import { PageWrapper } from '@/components';
import { useDocumentTitle } from '@/resources/hooks/useDocumentTitle';
import { ORG_PARAM, SEARCH_PARAM } from '@/resources/hooks';

import { PageLayoutWrapper } from '../common/PageLayoutWrapper';
import { PartyRepresentationProvider } from '../common/PartyRepresentationContext/PartyRepresentationContext';
import { ReporteePageHeading } from '../common/ReporteePageHeading';
import { RightsTabs } from '../common/RightsTabs/RightsTabs';
import { Breadcrumbs } from '../common/Breadcrumbs/Breadcrumbs';

import { AccessPackagePermissions } from './AccessPackagePermissions';
import { GuardianshipPermissions } from './GuardianshipPermissions';
import { InstancePermissions } from './InstancePermissions';
import { SingleRightsPermissions } from './SingleRightsPermissions';

// Search and service owner filter live in the URL, so the back link from a details page restores them.
const poaOverviewUrlParams = [SEARCH_PARAM, ORG_PARAM] as const;

export const PoaOverviewPage = () => {
  const { t } = useTranslation();
  const { data: reportee, isLoading } = useGetReporteeQuery();
  const { data: isAdmin, isLoading: isLoadingIsAdmin } = useGetIsAdminQuery();
  const name = formatEntityDisplayName(reportee);

  useDocumentTitle(t('poa_overview_page.page_title'));

  const partyUuid = getCookie('AltinnPartyUuid') || undefined;

  return (
    <PageWrapper>
      <PageLayoutWrapper>
        {!isAdmin && !isLoadingIsAdmin ? (
          <DsAlert data-color='warning'>{t('poa_overview_page.no_access_title')}</DsAlert>
        ) : (
          <PartyRepresentationProvider
            fromPartyUuid={partyUuid}
            actingPartyUuid={partyUuid ?? ''}
          >
            <Breadcrumbs items={['root', 'poa_overview']} />
            <ReporteePageHeading
              title={t('poa_overview_page.heading', { name })}
              reportee={reportee}
              isLoading={isLoading || isLoadingIsAdmin}
              downloadable
            />
            <RightsTabs
              packagesPanel={<AccessPackagePermissions />}
              singleRightsPanel={
                window.featureFlags.enableSingleRightsTabInPoaOverview ? (
                  <SingleRightsPermissions />
                ) : null
              }
              instancesPanel={<InstancePermissions />}
              roleAssignmentsPanel={null}
              guardianshipsPanel={<GuardianshipPermissions />}
              urlParams={poaOverviewUrlParams}
            />
          </PartyRepresentationProvider>
        )}
      </PageLayoutWrapper>
    </PageWrapper>
  );
};

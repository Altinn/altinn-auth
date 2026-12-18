import React from 'react';
import { useTranslation } from 'react-i18next';
import { DsAlert, DsParagraph } from '@altinn/altinn-components';

import { PageWrapper } from '@/components';
import type { AuthorizedPartyEntity } from '@/dataObjects/dtos/Party';
import { formatEntityDisplayName, isOrganization } from '@/resources/utils/reporteeUtils';
import { hasActivityLogPermission } from '@/resources/utils/permissionUtils';
import { useDocumentTitle } from '@/resources/hooks/useDocumentTitle';
import { useTabState } from '@/resources/hooks';
import {
  useGetIsAdminQuery,
  useGetIsMaskinportenAdminQuery,
  useGetReporteeQuery,
} from '@/rtk/features/userInfoApi';
import { useGetPartyFromLoggedInUserQuery } from '@/rtk/features/lookupApi';

import { AmTabs } from '../common/AmTabs/AmTabs';
import { Breadcrumbs } from '../common/Breadcrumbs/Breadcrumbs';
import { PageLayoutWrapper } from '../common/PageLayoutWrapper';
import { ReporteePageHeading } from '../common/ReporteePageHeading';

import { ActivityLogTab } from './ActivityLogTab';
import { type ActivityLogArea, type ActivityLogReporteeKind, activityLogAreas } from './types';

const tabLabelKeys: Record<ActivityLogArea, string> = {
  connections: 'activity_log_page.tab_connections',
  request: 'activity_log_page.tab_request',
  maskinporten: 'activity_log_page.tab_maskinporten',
};

/** Whether the log is shown for an organisation, the logged-in user, or another person. */
const getReporteeKind = (
  reportee: AuthorizedPartyEntity | undefined,
  currentUserId: string | undefined,
): ActivityLogReporteeKind => {
  if (isOrganization(reportee)) {
    return 'organization';
  }
  if (reportee && reportee.id === currentUserId) {
    return 'me';
  }
  return 'person';
};

export const ActivityLogPage = () => {
  const { t } = useTranslation();
  useDocumentTitle(t('activity_log_page.document_title'));

  const { data: reportee, isLoading: isLoadingReportee } = useGetReporteeQuery();
  const { data: isAdmin, isLoading: isLoadingIsAdmin } = useGetIsAdminQuery();
  const { data: isMaskinportenAdmin, isLoading: isLoadingIsMaskinportenAdmin } =
    useGetIsMaskinportenAdminQuery(undefined, { skip: !isOrganization(reportee) });
  const {
    data: currentUser,
    isLoading: isLoadingCurrentUser,
    isError: isCurrentUserError,
  } = useGetPartyFromLoggedInUserQuery();
  const reporteeName = formatEntityDisplayName(reportee);
  const reporteeKind = getReporteeKind(reportee, currentUser?.id);

  // For a person the directions depend on whether the log is the user's, so the log waits for
  // the user to be known, and is not shown if that cannot be found out.
  const needsCurrentUser = !!reportee && !isOrganization(reportee);
  const isLoadingPermissions =
    isLoadingReportee ||
    isLoadingIsAdmin ||
    isLoadingIsMaskinportenAdmin ||
    (needsCurrentUser && isLoadingCurrentUser);
  const isCurrentUserUnknown = needsCurrentUser && isCurrentUserError;
  const hasAccess = hasActivityLogPermission(isAdmin, isMaskinportenAdmin);

  // The Maskinporten area is for Maskinporten administrators; the other areas are for access managers.
  const availableAreas = activityLogAreas.filter((area) =>
    area === 'maskinporten' ? isMaskinportenAdmin === true : isAdmin === true,
  );
  const [activeTab, setActiveTab] = useTabState({
    tabs: availableAreas,
    defaultTab: availableAreas[0] ?? activityLogAreas[0],
  });

  return (
    <PageWrapper>
      <PageLayoutWrapper>
        {!isLoadingPermissions && !hasAccess ? (
          <DsAlert
            data-color='warning'
            role='alert'
          >
            {t('activity_log_page.no_access')}
          </DsAlert>
        ) : (
          <>
            <Breadcrumbs items={['root', 'activity_log']} />
            <ReporteePageHeading
              title={t('activity_log_page.heading', { name: reporteeName })}
              reportee={reportee}
              isLoading={isLoadingPermissions}
            />
            {!isLoadingPermissions && isCurrentUserUnknown && (
              <DsAlert
                data-color='danger'
                role='alert'
              >
                {t('activity_log_page.load_error')}
              </DsAlert>
            )}
            {!isLoadingPermissions && !isCurrentUserUnknown && (
              <AmTabs
                value={activeTab}
                onChange={setActiveTab}
              >
                <AmTabs.List>
                  {availableAreas.map((area) => (
                    <AmTabs.Tab
                      key={area}
                      value={area}
                      label={t(tabLabelKeys[area])}
                    />
                  ))}
                </AmTabs.List>
                {availableAreas.map((area) => (
                  <AmTabs.Panel
                    key={area}
                    value={area}
                  >
                    {area === 'request' ? (
                      // The log for the request area is added in a follow-up.
                      <DsParagraph data-color='info'>{t('activity_log_page.empty')}</DsParagraph>
                    ) : (
                      // Hidden tabs are rendered too; only the active one fetches its log.
                      <ActivityLogTab
                        area={area}
                        isActive={area === activeTab}
                        reporteeKind={reporteeKind}
                        reporteeName={reporteeName}
                      />
                    )}
                  </AmTabs.Panel>
                ))}
              </AmTabs>
            )}
          </>
        )}
      </PageLayoutWrapper>
    </PageWrapper>
  );
};

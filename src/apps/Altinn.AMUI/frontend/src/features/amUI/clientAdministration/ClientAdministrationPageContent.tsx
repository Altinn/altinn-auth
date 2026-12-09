import React from 'react';
import { Trans, useTranslation } from 'react-i18next';
import { DsAlert, DsHeading, DsParagraph, DsSkeleton } from '@altinn/altinn-components';
import { DatabaseIcon, PersonGroupIcon } from '@navikt/aksel-icons';

import { formatEntityDisplayName } from '@/resources/utils/reporteeUtils';
import { useGetIsClientAdminQuery, useGetReporteeQuery } from '@/rtk/features/userInfoApi';
import { ROLE_PARAM, SEARCH_PARAM, useTabState } from '@/resources/hooks';

import { AmTabs } from '../common/AmTabs/AmTabs';
import { usePartyRepresentation } from '../common/PartyRepresentationContext/PartyRepresentationContext';
import { ReporteePageHeading } from '../common/ReporteePageHeading/ReporteePageHeading';

import { ClientAdministrationAgentsTab } from './ClientAdministrationAgentsTab';
import { ClientAdministrationClientsTab } from './ClientAdministrationClientsTab';
import classes from './ClientAdministrationPageContent.module.css';

const clientAdministrationTabs = ['users', 'clients'] as const;
// Each tab keeps its search (and the clients tab its role filter) in the URL, so the back link from
// a details page restores them. They are cleared on a tab change.
const clientAdministrationUrlParams = [SEARCH_PARAM, ROLE_PARAM] as const;

export const ClientAdministrationPageContent = () => {
  const { t } = useTranslation();
  const { actingParty, isLoading: actorLoading } = usePartyRepresentation();

  const [activeTab, setActiveTab] = useTabState({
    tabs: clientAdministrationTabs,
    defaultTab: 'users',
    resetParams: clientAdministrationUrlParams,
  });

  const { data: reportee, isLoading: isLoadingReportee } = useGetReporteeQuery();
  const { data: isClientAdmin, isLoading: isLoadingIsClientAdmin } = useGetIsClientAdminQuery();

  if (isLoadingIsClientAdmin) {
    return (
      <>
        <DsHeading data-size='md'>
          <DsSkeleton variant='text'>
            <DsSkeleton
              variant='text'
              width={80}
            />
          </DsSkeleton>
        </DsHeading>
        <DsParagraph data-size='md'>
          <DsSkeleton
            variant='text'
            width={240}
          />
        </DsParagraph>
      </>
    );
  }

  if (isClientAdmin === false) {
    return (
      <DsAlert data-color='warning'>{t('client_administration_page.no_access_title')}</DsAlert>
    );
  }

  return (
    <>
      <div>
        <ReporteePageHeading
          title={t('client_administration_page.page_heading', {
            name: formatEntityDisplayName(actingParty),
          })}
          reportee={reportee}
          isLoading={isLoadingReportee || actorLoading}
        />
        <DsParagraph
          data-size='md'
          className={classes.pageDescription}
        >
          <Trans
            i18nKey='client_administration_page.forwarding_accesses_info'
            components={{
              a: (
                <a
                  target='_blank'
                  rel='noopener noreferrer'
                />
              ),
            }}
          />
        </DsParagraph>
      </div>
      <AmTabs
        value={activeTab}
        onChange={setActiveTab}
      >
        <AmTabs.List>
          <AmTabs.Tab
            value='users'
            label={t('client_administration_page.agents_tab_title')}
            icon={<PersonGroupIcon aria-hidden='true' />}
          />
          <AmTabs.Tab
            value='clients'
            label={t('client_administration_page.clients_tab_title')}
            icon={<DatabaseIcon aria-hidden='true' />}
          />
        </AmTabs.List>
        <AmTabs.Panel value='users'>
          {/* Only the active tab is mounted, as both tabs read the same search parameter. */}
          {activeTab === 'users' && <ClientAdministrationAgentsTab />}
        </AmTabs.Panel>
        <AmTabs.Panel value='clients'>
          {activeTab === 'clients' && <ClientAdministrationClientsTab />}
        </AmTabs.Panel>
      </AmTabs>
    </>
  );
};

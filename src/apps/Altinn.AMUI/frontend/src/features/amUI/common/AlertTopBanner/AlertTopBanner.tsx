import React from 'react';
import { Trans, useTranslation } from 'react-i18next';
import { Alert, type LanguageCode, Typography } from '@altinn/altinn-components';

import { useLanguageCode } from '@/resources/hooks/useLanguageCode';
import { useGetReporteeQuery } from '@/rtk/features/userInfoApi';
import { isOrganization } from '@/resources/utils/reporteeUtils';

import classes from './AlertTopBanner.module.css';

// The Altinn roles are turned off for good on the 6th of January 2027, Norwegian time (CET, UTC+1).
// The alert is shown for two weeks from that midnight, and only when the showAlertTopBanner feature
// flag is on, so it can be turned off if the phase-out is postponed.
export const ALERT_START = new Date('2027-01-06T00:00:00+01:00');
export const ALERT_END = new Date('2027-01-20T00:00:00+01:00');

export const isWithinAlertPeriod = (now: Date = new Date()): boolean =>
  now >= ALERT_START && now < ALERT_END;

/** Whether the alert is showing: the feature flag is on and the alert period has not passed. */
export const isAlertTopBannerActive = (): boolean =>
  window.featureFlags?.showAlertTopBanner === true && isWithinAlertPeriod();

type AlertAudience = 'person' | 'organization';

const INFO_URL = 'https://info.altinn.no';

const helpLinks: Record<AlertAudience, Record<'nb' | 'nn' | 'en', string>> = {
  person: {
    nb: `${INFO_URL}/nyheter/har-du-gitt-noen-tilgang-til-aa-hjelpe-deg-i-altinn-eller-faatt-tilgang-til-aa-hjelpe-andre/`,
    nn: `${INFO_URL}/nn/nyheiter/har-du-gitt-nokon-tilgang-til-aa-hjelpe-deg-i-altinn-eller-faatt-tilgang-til-aa-hjelpe-andre/`,
    en: `${INFO_URL}/en/news/have-you-given-someone-access-to-help-you-in-altinn-or-been-given-access-to-help-others/`,
  },
  organization: {
    nb: `${INFO_URL}/nyheter/altinn-rollene-fases-ut-innen-nyttaar-soerg-for-at-relevante-fullmakter-blir-med-videre/`,
    nn: `${INFO_URL}/nn/nyheiter/altinn-rollene-blir-fasa-ut-innan-nyttaar-soerg-for-at-relevante-fullmakter-blir-med-vidare/`,
    en: `${INFO_URL}/en/news/altinn-roles-are-being-phased-out-by-the-new-year-make-sure-relevant-authorisations-are-carried-over/`,
  },
};

const getHelpLink = (audience: AlertAudience, languageCode: LanguageCode): string => {
  const links = helpLinks[audience];
  return languageCode === 'en' || languageCode === 'nn' ? links[languageCode] : links.nb;
};

// Feature-flag and date gated warning shown at the top of every page after the Altinn roles are
// phased out. Persons and businesses get different messages, chosen by the party the user acts for.
export const AlertTopBanner = () => {
  const { t } = useTranslation();
  const languageCode = useLanguageCode();
  const isActive = isAlertTopBannerActive();
  const { data: reportee } = useGetReporteeQuery(undefined, { skip: !isActive });

  // Wait for the reportee, so the message for the wrong audience never flashes by.
  if (!isActive || !reportee) {
    return null;
  }

  // Everything that is not an organization, such as a self-identified user, is a private person.
  const audience: AlertAudience = isOrganization(reportee) ? 'organization' : 'person';

  return (
    <div
      className={classes.alert}
      data-testid='alert-top-banner'
    >
      <Alert
        variant='warning'
        heading={t(`alert_top_banner.${audience}.heading`)}
      >
        <Typography>
          <Trans
            i18nKey={`alert_top_banner.${audience}.content`}
            components={{
              a: (
                // eslint-disable-next-line jsx-a11y/anchor-has-content
                <a
                  href={getHelpLink(audience, languageCode)}
                  target='_blank'
                  rel='noopener noreferrer'
                />
              ),
            }}
          />
        </Typography>
      </Alert>
    </div>
  );
};

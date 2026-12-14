import React from 'react';
import { Trans, useTranslation } from 'react-i18next';
import { Alert, type LanguageCode, Typography } from '@altinn/altinn-components';

import { useLanguageCode } from '@/resources/hooks/useLanguageCode';

import classes from './AlertTopBanner.module.css';

// The Altinn roles are deactivated as a test for one day: the 8th of December 2026, Norwegian time
// (CET, UTC+1). The alert is shown from midnight to midnight that day, and only when the
// showAlertTopBanner feature flag is on, so it can be turned off if the test is postponed.
export const ALERT_START = new Date('2026-12-08T00:00:00+01:00');
export const ALERT_END = new Date('2026-12-09T00:00:00+01:00');

export const isWithinAlertPeriod = (now: Date = new Date()): boolean =>
  now >= ALERT_START && now < ALERT_END;

const getHelpLink = (languageCode: LanguageCode): string => {
  switch (languageCode) {
    case 'en':
      return 'https://info.altinn.no/en/help/access-and-power-of-attorney/';
    case 'nn':
      return 'https://info.altinn.no/nn/hjelp/tilgang-og-fullmakt/';
    default:
      return 'https://info.altinn.no/hjelp/tilgang-og-fullmakt/';
  }
};

// Feature-flag and date gated warning shown at the top of every page on the day the Altinn roles are
// deactivated for testing.
export const AlertTopBanner = () => {
  const { t } = useTranslation();
  const languageCode = useLanguageCode();

  if (window.featureFlags?.showAlertTopBanner !== true || !isWithinAlertPeriod()) {
    return null;
  }

  return (
    <div
      className={classes.alert}
      data-testid='alert-top-banner'
    >
      <Alert
        variant='warning'
        heading={t('alert_top_banner.heading')}
      >
        <Typography>
          <Trans
            i18nKey='alert_top_banner.content'
            components={{
              a: (
                // eslint-disable-next-line jsx-a11y/anchor-has-content
                <a
                  href={getHelpLink(languageCode)}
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

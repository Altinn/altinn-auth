import { useId, useState } from 'react';
import {
  DsButton,
  DsDetails,
  DsDialog,
  DsHeading,
  DsLink,
  DsParagraph,
  DsSkeleton,
} from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';

import classes from './LandingPage.module.css';

const PHASE_OUT_DIALOG_CLOSED_KEY = 'altinn2RolesPhaseOutDialogClosed';

interface LandingPageInfoCardProps {
  isLoading: boolean;
  isOrganization: boolean;
}

export const LandingPageInfoCard = ({ isLoading, isOrganization }: LandingPageInfoCardProps) => {
  const { t } = useTranslation();
  const textKey = isOrganization ? 'org' : 'priv';

  const phaseOutHeadingId = useId();
  const [isPhaseOutDialogClosed, setIsPhaseOutDialogClosed] = useState(
    () => localStorage.getItem(PHASE_OUT_DIALOG_CLOSED_KEY) !== null,
  );

  const closePhaseOutDialog = () => {
    localStorage.setItem(PHASE_OUT_DIALOG_CLOSED_KEY, 'true');
    setIsPhaseOutDialogClosed(true);
  };

  // The card and the dialog announce that the roles will be removed, so they go when the roles are.
  if (window.featureFlags?.showRolesRemovedAlert) {
    return null;
  }

  return (
    <>
      <div
        className='ds-card'
        data-color='warning'
        data-variant='tinted'
      >
        {isLoading ? (
          <DsSkeleton
            variant='rectangle'
            height={23}
            width='100%'
          />
        ) : (
          <DsDetails>
            <DsDetails.Summary className={classes.landingPageAlertSummary}>
              {t(`landing_page.alert_heading_${textKey}`)}
            </DsDetails.Summary>
            <DsDetails.Content>
              <div className={classes.landingPageAlert}>
                <DsParagraph data-size='sm'>
                  {t(`landing_page.alert_body_${textKey}_p1`)}
                </DsParagraph>
                <DsParagraph data-size='sm'>
                  {t(`landing_page.alert_body_${textKey}_p2`)}
                </DsParagraph>
                <DsLink
                  href={t('landing_page.alert_link_href')}
                  target='_blank'
                  rel='noreferrer'
                  data-size='sm'
                >
                  {t('landing_page.alert_link')}
                </DsLink>
              </div>
            </DsDetails.Content>
          </DsDetails>
        )}
      </div>
      <DsDialog
        open={!isLoading && isOrganization && !isPhaseOutDialogClosed}
        closeButton={false}
        closedby='none'
        onClose={closePhaseOutDialog}
        aria-labelledby={phaseOutHeadingId}
      >
        <div className={classes.landingPageAlert}>
          <DsHeading
            id={phaseOutHeadingId}
            level={2}
            data-size='sm'
          >
            {t('landing_page.phase_out_dialog_heading')}
          </DsHeading>
          <DsParagraph>{t('landing_page.phase_out_dialog_body')}</DsParagraph>
          <DsLink
            href={t('landing_page.alert_link_href')}
            target='_blank'
            rel='noreferrer'
          >
            {t('landing_page.phase_out_dialog_link')}
          </DsLink>
          <DsButton
            className={classes.phaseOutDialogButton}
            onClick={closePhaseOutDialog}
          >
            {t('landing_page.phase_out_dialog_button')}
          </DsButton>
        </div>
      </DsDialog>
    </>
  );
};

import React from 'react';
import { Trans, useTranslation } from 'react-i18next';
import {
  Button,
  DsParagraph,
  Timeline,
  TimelineActivity,
  TimelineSegment,
} from '@altinn/altinn-components';

import { useLanguageCode } from '@/resources/hooks/useLanguageCode';

import type { ActivityLogArea, ActivityLogDirection, ActivityLogDto } from './types';
import {
  formatActivityLogTimestamp,
  getActivityLogColor,
  getActivityLogLocale,
  getActivityLogSentence,
} from './activityLogUtils';
import classes from './ActivityLogTimeline.module.css';

interface ActivityLogTimelineProps {
  area: ActivityLogArea;
  direction: ActivityLogDirection;
  /** Display name of the reportee the log is shown for. */
  reporteeName: string;
  /** Entries as returned by the API, newest first. */
  entries: ActivityLogDto[];
  isLoading?: boolean;
  /** Whether more entries can be fetched with `onLoadMore`. */
  hasMore?: boolean;
  isLoadingMore?: boolean;
  onLoadMore?: () => void;
}

/** The list of entries, named so that assistive technology can tell it from the filter lists. */
const ActivityLogList = (props: React.ComponentProps<'ul'>) => {
  const { t } = useTranslation();
  return (
    <ul
      aria-label={t('activity_log_page.list_label')}
      {...props}
    />
  );
};

export const ActivityLogTimeline = ({
  area,
  direction,
  reporteeName,
  entries,
  isLoading = false,
  hasMore = false,
  isLoadingMore = false,
  onLoadMore,
}: ActivityLogTimelineProps) => {
  const { t, i18n } = useTranslation();
  const locale = getActivityLogLocale(useLanguageCode());

  if (isLoading) {
    return <ActivityLogTimelineSkeleton />;
  }

  if (entries.length === 0) {
    return null;
  }

  return (
    <div className={classes.timeline}>
      <Timeline as={ActivityLogList}>
        {entries.map((entry) => {
          const color = getActivityLogColor(entry);
          const sentence = getActivityLogSentence({
            entry,
            area,
            direction,
            reporteeName,
            t,
            exists: (key) => i18n.exists(key),
          });
          return (
            <TimelineSegment
              key={entry.id}
              unread
              color={color}
              variant='base'
              datetime={entry.when}
              byline={formatActivityLogTimestamp(entry.when, t, locale)}
            >
              <TimelineActivity>
                <DsParagraph
                  data-size='sm'
                  className={classes.entryText}
                >
                  <Trans
                    i18nKey={sentence.key}
                    values={sentence.values}
                    components={[
                      <span
                        key='counterpart'
                        className={classes.partyName}
                      />,
                    ]}
                  />
                  {sentence.byKey && <> {t(sentence.byKey, sentence.values)}</>}
                </DsParagraph>
              </TimelineActivity>
            </TimelineSegment>
          );
        })}
      </Timeline>
      {hasMore && (
        <div className={classes.loadMore}>
          <Button
            variant='outline'
            onClick={onLoadMore}
            loading={isLoadingMore}
            disabled={isLoadingMore}
          >
            {t('activity_log_page.load_more')}
          </Button>
        </div>
      )}
    </div>
  );
};

const ActivityLogTimelineSkeleton = () => (
  <div aria-hidden='true'>
    <Timeline>
      {[0, 1, 2].map((index) => (
        <TimelineSegment
          key={index}
          loading
          byline='xxxxxxxxxxxxxxxxxxxxx'
        >
          <TimelineActivity loading>
            xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx
          </TimelineActivity>
        </TimelineSegment>
      ))}
    </Timeline>
  </div>
);

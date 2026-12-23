import React, { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { Button, DsLink, DsParagraph, List } from '@altinn/altinn-components';
import { FileTextIcon } from '@navikt/aksel-icons';

import { amUIPath } from '@/routes/paths';

import { DebouncedSearchField } from '../common/DebouncedSearchField/DebouncedSearchField';
import { SearchHitsStatus } from '../common/SearchHitsStatus/SearchHitsStatus';

import type { HandledDirection } from './HandledRequestModal/useHandledRequests';
import { HandledRequestsSection } from './HandledRequestsSection';
import { useFilteredRequests } from './useFilteredRequests';
import type { Request } from './types';
import classes from './RequestPage.module.css';

const PAGE_SIZE = 7;

interface RequestListProps {
  pendingRequests: Request[] | undefined;
  handledRequests: Request[] | undefined;
  direction: HandledDirection;
  renderItem: (request: Request) => React.ReactNode;
}

export const RequestList = ({
  pendingRequests,
  handledRequests,
  direction,
  renderItem,
}: RequestListProps) => {
  const { t } = useTranslation();
  const [searchString, setSearchString] = useState('');
  const [currentPage, setCurrentPage] = useState(1);
  const filteredRequests = useFilteredRequests(pendingRequests, searchString);
  const filteredHandledRequests = useFilteredRequests(handledRequests, searchString);

  useEffect(() => {
    setCurrentPage(1);
  }, [searchString]);

  const hasSearchableRequests = (pendingRequests?.length ?? 0) + (handledRequests?.length ?? 0) > 0;
  const paginatedRequests = filteredRequests.slice(0, PAGE_SIZE * currentPage);
  const hasNextPage = filteredRequests.length > PAGE_SIZE * currentPage;
  const searchHits = !searchString.trim()
    ? undefined
    : handledRequests?.length
      ? [
          { count: filteredRequests.length, listHeading: t('request_page.pending_requests_title') },
          {
            count: filteredHandledRequests.length,
            listHeading: t('request_page.handled_requests_title'),
          },
        ]
      : filteredRequests.length;

  return (
    <>
      <div className={classes.searchRow}>
        {hasSearchableRequests && (
          <div>
            <DebouncedSearchField
              placeholder={t('request_page.search_placeholder')}
              setDebouncedSearchString={setSearchString}
            />
          </div>
        )}
        {window.featureFlags?.enableActivityLog && (
          <DsLink
            asChild
            className={classes.activityLogLink}
          >
            <Link to={`/${amUIPath.ActivityLog}#request`}>
              <FileTextIcon
                aria-hidden='true'
                fontSize={24}
              />
              <span>{t('request_page.view_activity_log')}</span>
            </Link>
          </DsLink>
        )}
      </div>
      <SearchHitsStatus
        hits={searchHits}
        searchString={searchString}
      />
      {searchString && filteredRequests.length === 0 && filteredHandledRequests.length === 0 && (
        <DsParagraph className={classes.noResults}>
          {t('request_page.no_search_results', { searchTerm: searchString })}
        </DsParagraph>
      )}
      <List>{paginatedRequests.map(renderItem)}</List>
      {hasNextPage && (
        <div className={classes.showMoreButtonContainer}>
          <Button
            className={classes.showMoreButton}
            onClick={() => setCurrentPage((prevPage) => prevPage + 1)}
            variant='outline'
            size='md'
          >
            {t('common.show_more')}
          </Button>
        </div>
      )}
      <HandledRequestsSection
        handledRequests={handledRequests}
        direction={direction}
        searchString={searchString}
      />
    </>
  );
};

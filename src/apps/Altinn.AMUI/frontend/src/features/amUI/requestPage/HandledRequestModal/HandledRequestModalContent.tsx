import { type ReactNode, type RefObject, useMemo } from 'react';
import { Link } from 'react-router';
import {
  AccessPackageListItem,
  DsAlert,
  DsHeading,
  DsLink,
  DsParagraph,
  List,
  ResourceListItem,
} from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';
import { CheckmarkCircleIcon, ChevronRightIcon, CircleSlashIcon } from '@navikt/aksel-icons';

import { amUIPath } from '@/routes/paths';
import type { ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';
import type { AccessPackage } from '@/rtk/features/accessPackageApi';

import {
  isApprovedStatus,
  processedStatusLabelKey,
  type Request,
  type ProcessedStatus,
} from '../types';
import { ResourceList } from '../../common/ResourceList/ResourceList';
import { RequestResourceDetail } from '../RequestReviewModal/RequestResourceDetail';
import { RequestPackageDetail } from '../RequestReviewModal/RequestPackageDetail';
import { useRestoreFocus, useRestoreFocusTarget } from '../../common/RestoreFocus';
import { TwoStepDialog } from '../../common/TwoStepDialog';
import classes from '../RequestReviewModal/RequestReviewModal.module.css';

import {
  useHandledRequests,
  type HandledDirection,
  type HandledResourceItem,
} from './useHandledRequests';

interface HandledRequestModalContentProps {
  modalRef: RefObject<HTMLDialogElement | null>;
  request: Request | null;
  direction: HandledDirection;
  onClose: () => void;
}

export const HandledRequestModalContent = ({
  modalRef,
  request,
  direction,
  onClose,
}: HandledRequestModalContentProps) => {
  const { t } = useTranslation();
  const restoreFocus = useRestoreFocus();

  const {
    isLoadingRequests,
    isFetchingRequests,
    loadRequestsError,
    handledResources,
    handledPackages,
    selectedResourceItem,
    selectedPackageItem,
    handleSelection,
    resetSelection,
  } = useHandledRequests(request, direction);

  const isReceived = direction === 'received';
  const isDetailView = !!selectedResourceItem || !!selectedPackageItem;

  const handleBack = () => {
    const focusTargetId = selectedResourceItem?.requestId ?? selectedPackageItem?.requestId;
    if (focusTargetId) {
      restoreFocus.requestFocus(focusTargetId);
    }
    resetSelection();
  };

  const itemControls = (status?: ProcessedStatus) => {
    const chevron = (
      <ChevronRightIcon
        className={classes.chevronIcon}
        aria-hidden='true'
      />
    );
    if (!status) {
      return chevron;
    }
    return (
      <span className={classes.processedStatus}>
        <DsParagraph data-size='md'>{t(processedStatusLabelKey[status])}</DsParagraph>
        {isApprovedStatus(status) ? (
          <CheckmarkCircleIcon
            className={classes.approvedIcon}
            aria-hidden='true'
          />
        ) : (
          <CircleSlashIcon
            className={classes.rejectedIcon}
            aria-hidden='true'
          />
        )}
        {chevron}
      </span>
    );
  };

  // The same resource can be in several handled requests, and `ResourceList` identifies a row by
  // the resource's identifier unless told otherwise. Each row carries its request id, which is used
  // as the row id and to find the handled request again on select and when rendering controls.
  const resourceRows = useMemo<(ServiceResource & { requestId: string })[]>(
    () => handledResources.map((item) => ({ ...item.resource, requestId: item.requestId })),
    [handledResources],
  );
  const resourceItemById = useMemo(
    () =>
      new Map<string, HandledResourceItem>(handledResources.map((item) => [item.requestId, item])),
    [handledResources],
  );

  let content: ReactNode = null;

  if (loadRequestsError) {
    content = <DsAlert data-color='danger'>{t('request_page.error_loading_requests')}</DsAlert>;
  } else if (request !== null && selectedResourceItem) {
    const { resource, outcome, handledRights } = selectedResourceItem;
    content = (
      <RequestResourceDetail
        resource={resource}
        toPartyName={request.displayPartyName || ''}
        processedStatus={outcome.status}
        handledAt={outcome.handledAt}
        handledByName={isReceived ? outcome.handledByName : undefined}
        handledRights={handledRights}
      />
    );
  } else if (request !== null && selectedPackageItem) {
    const { package: pkg, outcome } = selectedPackageItem;
    content = (
      <RequestPackageDetail
        pkg={pkg}
        toPartyName={request.displayPartyName || ''}
        processedStatus={outcome.status}
        handledAt={outcome.handledAt}
        handledByName={isReceived ? outcome.handledByName : undefined}
      />
    );
  } else if (request !== null) {
    content = (
      <div className={classes.reviewListView}>
        {isReceived && (
          <DsLink
            asChild
            className={classes.userLink}
          >
            <Link to={`/${amUIPath.Users}/${request.partyUuid}?returnTo=/${amUIPath.Requests}`}>
              {t('request_page.review_user_link', { name: request.displayPartyName })}
            </Link>
          </DsLink>
        )}
        {(isLoadingRequests || isFetchingRequests) &&
        handledPackages.length === 0 &&
        handledResources.length === 0 ? (
          <List>
            {Array.from(
              { length: request.numberOfRequests || 2 },
              (_, index) => `placeholder-${index}`,
            ).map((placeholderId) => (
              <ResourceListItem
                key={placeholderId}
                id={placeholderId}
                resourceName='xxxxxxxxxxxxxxxxxxxx'
                ownerName='xxxxxxxxx xxxxxxxxxxx'
                loading
                as='div'
                interactive={false}
                shadow='none'
              />
            ))}
          </List>
        ) : (
          <>
            {handledPackages.length > 0 && (
              <>
                <DsHeading
                  level={2}
                  data-size='2xs'
                  id='handled-package-list-heading'
                >
                  {t('request_page.package_list_title')}
                </DsHeading>
                <List aria-labelledby='handled-package-list-heading'>
                  {handledPackages.map((item) => (
                    <PackageHandledRow
                      key={item.requestId}
                      requestId={item.requestId}
                      pkg={item.package}
                      controls={itemControls(item.outcome.status)}
                      onClick={() => handleSelection({ packageItem: item })}
                    />
                  ))}
                </List>
              </>
            )}
            {handledResources.length > 0 && (
              <>
                <DsHeading
                  level={2}
                  data-size='2xs'
                  id='handled-service-list-heading'
                >
                  {t('request_page.resource_list_title')}
                </DsHeading>
                <ResourceList
                  aria-labelledby='handled-service-list-heading'
                  size='xs'
                  border='dotted'
                  enableSearch={false}
                  resources={resourceRows}
                  getRowId={(resource) => resource.requestId}
                  onSelect={(resource) =>
                    handleSelection({ resourceItem: resourceItemById.get(resource.requestId) })
                  }
                  renderControls={(resource) =>
                    itemControls(resourceItemById.get(resource.requestId)?.outcome.status)
                  }
                />
              </>
            )}
          </>
        )}
      </div>
    );
  }

  return (
    <TwoStepDialog
      ref={modalRef}
      className={classes.reviewModal}
      title={
        isReceived
          ? t('request_page.handled_received_modal_title', {
              fromPartyName: request?.displayPartyName,
            })
          : t('request_page.handled_sent_modal_title', { fromPartyName: request?.displayPartyName })
      }
      isDetailView={isDetailView}
      onBack={handleBack}
      onClose={onClose}
      restoreFocus={restoreFocus}
    >
      {content}
    </TwoStepDialog>
  );
};

interface PackageHandledRowProps {
  requestId: string;
  pkg: AccessPackage;
  controls: ReactNode;
  onClick: () => void;
}

const PackageHandledRow = ({ requestId, pkg, controls, onClick }: PackageHandledRowProps) => {
  const { t } = useTranslation();
  useRestoreFocusTarget(requestId);
  return (
    <AccessPackageListItem
      id={requestId}
      name={pkg.name}
      description={t('access_packages.package_number_of_resources', {
        count: pkg.resources.length,
      })}
      interactive
      size='xs'
      border='dotted'
      controls={controls}
      onClick={onClick}
    />
  );
};

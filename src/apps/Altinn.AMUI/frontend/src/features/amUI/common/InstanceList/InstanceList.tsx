import { type ComponentProps, type ElementType, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  DialogListItem,
  DsParagraph,
  List,
  type DialogListItemProps,
} from '@altinn/altinn-components';
import type { TFunction } from 'i18next';

import { useRestoreFocusTarget } from '@/features/amUI/common/RestoreFocus';
import { type InstanceDelegation } from '@/rtk/features/instanceApi';
import { SEARCH_PARAM, useUrlSearchParam } from '@/resources/hooks';

import { DebouncedSearchField } from '../DebouncedSearchField/DebouncedSearchField';
import { SearchHitsStatus } from '../SearchHitsStatus/SearchHitsStatus';

import { InstanceListSkeleton } from './InstanceListSkeleton';
import { InstanceInboxLink } from './InstanceInboxLink';
import {
  getInstanceShortId,
  instanceRowId,
  resolveInstanceTitle,
  toInstancePresentationData,
} from './instanceListUtils';
import classes from './InstanceList.module.css';

const InstanceListItemRow = ({
  id,
  ...props
}: ComponentProps<typeof DialogListItem> & { interactive?: boolean }) => {
  useRestoreFocusTarget(id ?? '');
  return (
    <DialogListItem
      id={id}
      {...props}
    />
  );
};

interface InstanceListProps {
  instances: InstanceDelegation[];
  isLoading?: boolean;
  getItemAs?: (item: InstanceDelegation) => ElementType | undefined;
  onSelect?: (instance: InstanceDelegation) => void;
  interactive?: boolean;
  /** Keeps the search in the URL, so it is restored when navigating back to the list. */
  persistSearchInUrl?: boolean;
}

const getResolvedInstanceTitle = (
  instanceDelegation: InstanceDelegation,
  t: TFunction,
  language: string,
) =>
  resolveInstanceTitle(
    toInstancePresentationData(instanceDelegation),
    instanceDelegation.resource,
    t,
    language,
  );

export const InstanceList = ({
  instances,
  isLoading = false,
  getItemAs,
  onSelect,
  interactive,
  persistSearchInUrl = false,
}: InstanceListProps) => {
  const { t, i18n } = useTranslation();
  const [debouncedSearchString, setDebouncedSearchString] = useUrlSearchParam(
    SEARCH_PARAM,
    persistSearchInUrl,
  );
  // Only seeds the field: passing the live value would reset it under the user while typing.
  const [initialSearch] = useState(debouncedSearchString);
  const hasSearch = debouncedSearchString.trim().length > 0;

  const filteredInstances = useMemo(() => {
    const instanceList = instances ?? [];

    if (!hasSearch) {
      return instanceList;
    }

    const normalizedSearch = debouncedSearchString.trim().toLowerCase();

    return instanceList.filter((instanceDelegation) =>
      [
        getResolvedInstanceTitle(instanceDelegation, t, i18n.language),
        instanceDelegation.resource.title,
        instanceDelegation.resource.resourceOwnerName,
      ]
        .join(' ')
        .toLowerCase()
        .includes(normalizedSearch),
    );
  }, [debouncedSearchString, hasSearch, i18n.language, instances, t]);

  return (
    <>
      <DebouncedSearchField
        placeholder={t('poa_overview_page.instances_tab.search_label')}
        setDebouncedSearchString={setDebouncedSearchString}
        initialValue={initialSearch}
      />
      <div>
        <SearchHitsStatus
          hits={hasSearch ? filteredInstances.length : undefined}
          searchString={debouncedSearchString}
        />
        {isLoading ? (
          <InstanceListSkeleton />
        ) : filteredInstances.length > 0 ? (
          <List>
            {filteredInstances.map((instanceDelegation) => {
              const { instance, resource, dialogLookup } = instanceDelegation;
              const title = getResolvedInstanceTitle(instanceDelegation, t, i18n.language);
              const serviceTitle = resource.title ?? resource.identifier;
              const item: DialogListItemProps = {
                id: instanceRowId(instanceDelegation),
                title,
                sender: {
                  name: resource.resourceOwnerName ?? '',
                  type: 'company',
                  imageUrl: resource.resourceOwnerLogoUrl ?? undefined,
                  imageUrlAlt: resource.resourceOwnerName ?? '',
                },
                summary:
                  serviceTitle && serviceTitle !== title
                    ? `${t('instance.service_title_label')}: ${serviceTitle}`
                    : undefined,
                extendedStatusLabel: `${t('instance.instance_id_label')}: ${getInstanceShortId(instance.refId)}`,
              };
              const Component = getItemAs?.(instanceDelegation);
              const className =
                dialogLookup && dialogLookup.status !== 'Success' ? classes.subtleTitle : undefined;

              return (
                <InstanceListItemRow
                  key={item.id}
                  size='md'
                  color='neutral'
                  as={Component ?? (onSelect ? 'button' : undefined)}
                  interactive={interactive || !!onSelect}
                  onClick={onSelect ? () => onSelect(instanceDelegation) : undefined}
                  className={className}
                  {...item}
                  controls={<InstanceInboxLink instance={instanceDelegation} />}
                />
              );
            })}
          </List>
        ) : (
          <DsParagraph>
            {hasSearch
              ? t('poa_overview_page.instances_tab.no_search_results')
              : t('poa_overview_page.instances_tab.no_results')}
          </DsParagraph>
        )}
      </div>
    </>
  );
};

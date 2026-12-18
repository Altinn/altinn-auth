import React from 'react';
import {
  DsParagraph,
  List,
  ResourceListItem,
  type ResourceListItemProps,
} from '@altinn/altinn-components';
import { useTranslation } from 'react-i18next';
import cn from 'classnames';

import { useRestoreFocusTarget } from '@/features/amUI/common/RestoreFocus';
import { useDebouncedValue } from '@/resources/hooks';
import type { ServiceResource } from '@/rtk/features/singleRights/singleRightsApi';

import { ResourceFilterToolbar } from '../ResourceFilterToolbar/ResourceFilterToolbar';
import { SearchHitsStatus } from '../SearchHitsStatus/SearchHitsStatus';

import { ResourceDetails } from './ResourceDetails';
import classes from './ResourceList.module.css';
import { SkeletonResourceList } from './SkeletonResourceList';
import { useFilteredResources } from './useFilteredResources';
import { isExpiredResource } from './utils';

interface ResourceListItemRowProps extends React.ComponentProps<typeof ResourceListItem> {
  resourceId: string;
  actionControlId?: string;
}

const ResourceListItemRow = ({
  resourceId,
  actionControlId,
  ...props
}: ResourceListItemRowProps) => {
  useRestoreFocusTarget(resourceId);
  useRestoreFocusTarget(actionControlId ?? '');
  return <ResourceListItem {...props} />;
};

export interface ResourceListProps<TResource extends ServiceResource = ServiceResource> {
  resources: TResource[];
  isLoading?: boolean;
  noResourcesText?: string;
  enableSearch?: boolean;
  searchPlaceholder?: string;
  /** Called when a row is clicked. Without it, clicking a row opens the resource's details dialog. */
  onSelect?: (resource: TResource) => void;
  /**
   * Renders each row as a custom element, e.g. a router Link pointing at the resource's own page.
   * A row with a custom element is always interactive and never opens the details dialog.
   */
  getItemAs?: (resource: TResource) => React.ElementType | undefined;
  size?: ResourceListItemProps['size'];
  /** Rows are interactive unless set to false: they either call onSelect or open the details dialog. */
  interactive?: boolean;
  enableMaxHeight?: boolean;
  renderControls?: (resource: TResource) => React.ReactNode;
  getDescriptionText?: (resource: TResource, index: number) => string | undefined;
  /** Text matched by the search field besides name and owner. Defaults to the description. */
  getSearchableText?: (resource: TResource) => string;
  getHasAccess?: (resource: TResource) => boolean;
  getActionControlId?: (resource: TResource) => string;
  /**
   * The id of a row: its React key, its DOM id and the id focus is restored to. Defaults to the
   * resource's identifier. Set it when the same resource can be in the list more than once.
   */
  getRowId?: (resource: TResource) => string;
  border?: ResourceListItemProps['border'];
  ariaLabelledBy?: string;
  className?: string;
}

export const ResourceList = <TResource extends ServiceResource = ServiceResource>({
  resources,
  isLoading,
  noResourcesText,
  enableSearch = true,
  searchPlaceholder,
  onSelect,
  getItemAs,
  size,
  interactive = true,
  enableMaxHeight = false,
  renderControls,
  getDescriptionText,
  getSearchableText,
  getHasAccess,
  getActionControlId,
  getRowId,
  border = 'none',
  ariaLabelledBy,
  className,
}: ResourceListProps<TResource>) => {
  const { t } = useTranslation();
  const [search, setSearch] = React.useState('');
  const debouncedSearch = useDebouncedValue(search, search ? 300 : 0);
  const [filterState, setFilterState] = React.useState<string[]>([]);
  const [includeExpired, setIncludeExpired] = React.useState<boolean>(false);
  const [selected, setSelected] = React.useState<TResource | null>(null);
  const hasExpiredResources = React.useMemo(
    () => resources && resources.some(isExpiredResource),
    [resources],
  );

  const handleSelect = React.useCallback(
    (resource: TResource) => (onSelect ? onSelect(resource) : setSelected(resource)),
    [onSelect],
  );

  const closeDetails = React.useCallback(() => setSelected(null), []);

  const { resources: filteredResources } = useFilteredResources<TResource>({
    resources,
    serviceOwnerFilter: filterState,
    searchString: enableSearch ? debouncedSearch : '',
    includeExpiredResources: enableSearch ? includeExpired : true,
    getDescription: getSearchableText,
  });

  const serviceOwnerOptions = React.useMemo(() => {
    const uniqueOwners = new Map<string, { value: string; label: string; count: number }>();
    resources.forEach((res) => {
      const code = res.resourceOwnerOrgcode;
      if (code) {
        const existing = uniqueOwners.get(code);
        if (existing) {
          existing.count = (existing.count ?? 1) + 1;
        } else {
          uniqueOwners.set(code, { value: code, label: res.resourceOwnerName ?? '', count: 1 });
        }
      }
    });
    return Array.from(uniqueOwners.values());
  }, [resources]);

  return (
    <div className={cn(classes.container, className)}>
      {enableSearch && (
        <div className={classes.searchAndAdd}>
          <ResourceFilterToolbar
            search={search}
            setSearch={setSearch}
            filterState={filterState}
            setFilterState={setFilterState}
            serviceOwnerOptions={serviceOwnerOptions}
            searchPlaceholder={searchPlaceholder}
            expiredToggle={
              hasExpiredResources
                ? { checked: includeExpired, onChange: setIncludeExpired }
                : undefined
            }
          />
        </div>
      )}
      {enableSearch && (
        <SearchHitsStatus
          hits={debouncedSearch.trim() ? filteredResources.length : undefined}
          searchString={debouncedSearch}
          className={classes.searchHits}
        />
      )}
      {isLoading ? (
        <SkeletonResourceList size={size} />
      ) : (
        <>
          {resources.length === 0 && !debouncedSearch && (
            <DsParagraph data-size='md'>
              {noResourcesText ?? t('resource_list.no_resources')}
            </DsParagraph>
          )}
          {enableSearch && debouncedSearch.length > 0 && filteredResources.length === 0 && (
            <DsParagraph data-size='md'>
              {t('resource_list.no_resources_filtered', { searchTerm: debouncedSearch })}
            </DsParagraph>
          )}
          <div
            className={cn(classes.resourceListContainer, { [classes.maxHeight]: enableMaxHeight })}
          >
            {filteredResources.length > 0 && (
              <List aria-labelledby={ariaLabelledBy}>
                {filteredResources.map((resource, index) => {
                  const resourceId =
                    getRowId?.(resource) || resource.identifier || `resource-${index}`;
                  const ownerName = resource.resourceOwnerName ?? '';
                  const description = getDescriptionText?.(resource, index);
                  const customAs = getItemAs?.(resource);
                  const itemInteractive = !!customAs || interactive;
                  const itemAs = customAs ?? (itemInteractive ? 'button' : 'div');
                  const itemSize = size ?? 'xs';
                  const handleClick =
                    !customAs && itemInteractive ? () => handleSelect(resource) : undefined;
                  const itemShadow = itemInteractive ? undefined : 'none';
                  const titleBadge = isExpiredResource(resource)
                    ? { label: t('resource_list.expired_badge'), color: 'neutral' as const }
                    : undefined;

                  const actionControlId = getActionControlId?.(resource);
                  return (
                    <ResourceListItemRow
                      key={resourceId}
                      resourceId={resourceId}
                      actionControlId={actionControlId}
                      id={resourceId}
                      resourceName={resource.title ?? ''}
                      ownerName={ownerName}
                      description={description}
                      ownerLogoUrl={resource.resourceOwnerLogoUrl || undefined}
                      ownerLogoUrlAlt={ownerName}
                      as={itemAs}
                      size={itemSize}
                      titleAs='span'
                      interactive={itemInteractive}
                      onClick={handleClick}
                      titleBadge={titleBadge}
                      variant={getHasAccess?.(resource) ? 'tinted' : 'default'}
                      controls={renderControls?.(resource)}
                      loading={false}
                      shadow={itemShadow}
                      border={border}
                    />
                  );
                })}
              </List>
            )}
          </div>
        </>
      )}

      {!onSelect && (
        <ResourceDetails
          resource={selected}
          onClose={closeDetails}
        />
      )}
    </div>
  );
};

import { useState } from 'react';
import { Link } from 'react-router';
import { useTranslation } from 'react-i18next';

import { SEARCH_PARAM, useUrlSearchParam, useWithReturnTo } from '@/resources/hooks';

import { AccessPackageList } from '../common/AccessPackageList/AccessPackageList';
import { DebouncedSearchField } from '../common/DebouncedSearchField/DebouncedSearchField';

export const GuardianshipPermissions = () => {
  const { t } = useTranslation();

  const [debouncedSearchString, setDebouncedSearchString] = useUrlSearchParam(SEARCH_PARAM);
  // Only seeds the field: passing the live value would reset it under the user while typing.
  const [initialSearch] = useState(debouncedSearchString);
  const withReturnTo = useWithReturnTo();

  return (
    <>
      <DebouncedSearchField
        placeholder={t('guardianships.search_label')}
        setDebouncedSearchString={setDebouncedSearchString}
        initialValue={initialSearch}
      />

      <AccessPackageList
        searchString={debouncedSearchString}
        minimizeAvailablePackages={false}
        showAvailableToggle={false}
        showPermissions
        showAllPackages={true}
        showAllAreas={true}
        showOnlyGuardianships
        showPackagesCount={false}
        packageAs={(props) => {
          const { packageId, ...rest } = props;
          return (
            <Link
              to={withReturnTo(`/poa-overview/access-package/${packageId}?parentTab=guardianships`)}
              {...rest}
            />
          );
        }}
        noPackagesText={t('access_packages.no_packages')}
        firstHeadingLevel={2}
      />
    </>
  );
};

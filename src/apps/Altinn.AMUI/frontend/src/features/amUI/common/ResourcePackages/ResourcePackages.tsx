import * as React from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useLocation } from 'react-router';
import { DsLink, DsParagraph } from '@altinn/altinn-components';

import { useSearchQuery, type AccessPackage } from '@/rtk/features/accessPackageApi';
import { useGetIsAdminQuery } from '@/rtk/features/userInfoApi';
import { PartyType } from '@/dataObjects/dtos/Party';

import { usePartyRepresentation } from '../PartyRepresentationContext/PartyRepresentationContext';

interface ResourcePackagesProps {
  resourceIdentifier: string;
  linkTo?: 'packagesTab' | 'poaOverview';
}

export const ResourcePackages = ({ resourceIdentifier, linkTo }: ResourcePackagesProps) => {
  const { t, i18n } = useTranslation();
  const [showAll, setShowAll] = React.useState(false);
  const { search } = useLocation();
  const { data: isAdmin } = useGetIsAdminQuery();
  const { fromParty } = usePartyRepresentation();
  const { data: accessAreas } = useSearchQuery({
    searchString: '',
    language: i18n.language,
    typeName: '',
  });

  const typeName = fromParty?.type === PartyType.Organization ? 'Organisasjon' : 'Person';
  const packages =
    accessAreas
      ?.filter((area) => fromParty && area.typeName === typeName)
      .flatMap((area) => area.accessPackages)
      .filter(
        (pkg) =>
          pkg.isAssignable !== false &&
          pkg.resources.some((r) => r.identifier === resourceIdentifier),
      ) ?? [];

  if (packages.length === 0) {
    return null;
  }

  const renderPackage = (pkg: AccessPackage) =>
    linkTo === 'packagesTab' ? (
      <DsLink asChild>
        <Link
          to={{ search, hash: '#packages' }}
          state={{ packageId: pkg.id }}
          onClick={(event) => event.currentTarget.closest('dialog')?.close()}
        >
          {pkg.name}
        </Link>
      </DsLink>
    ) : linkTo === 'poaOverview' && isAdmin ? (
      <DsLink asChild>
        <Link to={`/poa-overview/access-package/${pkg.id}`}>{pkg.name}</Link>
      </DsLink>
    ) : (
      pkg.name
    );

  return (
    <DsParagraph>
      {t('common.belongs_to_package', { count: packages.length })}{' '}
      {(showAll ? packages : packages.slice(0, 3)).map((pkg, index) => (
        <React.Fragment key={pkg.id}>
          {index > 0 && ', '}
          {renderPackage(pkg)}
        </React.Fragment>
      ))}
      {packages.length > 3 && (
        <>
          {showAll ? ' ' : ` ${t('common.and')} `}
          <DsLink asChild>
            <button
              type='button'
              aria-expanded={showAll}
              onClick={() => setShowAll(!showAll)}
            >
              {showAll
                ? t('common.show_less')
                : t('common.count_more', { count: packages.length - 3 })}
            </button>
          </DsLink>
        </>
      )}
    </DsParagraph>
  );
};

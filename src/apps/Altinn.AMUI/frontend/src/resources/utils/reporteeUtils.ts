import { formatDate, formatDisplayName } from '@altinn/altinn-components';
import { t } from 'i18next';

import { PartyType, type AuthorizedPartyEntity, type PartyEntity } from '@/dataObjects/dtos/Party';

const SUBUNIT_TYPES = ['BEDR', 'AAFY', 'ADOS'];
const LOCKED_SYSTEM_USER_TYPE = 'SystemUserLocked';

/** The parts of a PartyEntity needed to format its name. */
type NamedEntity = Pick<PartyEntity, 'name' | 'type'>;
/** Anything that may carry a party type. */
type TypedEntity = Partial<Pick<NamedEntity, 'type'>>;

export const isOrganization = (entity: TypedEntity | null | undefined): boolean => {
  return entity?.type === PartyType.Organization;
};

export const isSystemUser = (entity: TypedEntity | null | undefined): boolean => {
  return entity?.type === PartyType.SystemUser;
};

export const isPerson = (reportee?: AuthorizedPartyEntity): boolean => {
  return reportee?.type === PartyType.Person;
};

/** Standard system users have their rights set by the vendor, so they can't be added or revoked. */
export const isRightsLocked = (
  entity: Partial<Pick<PartyEntity, 'type' | 'unitType'>> | null | undefined,
): boolean => {
  return isSystemUser(entity) && entity?.unitType === LOCKED_SYSTEM_USER_TYPE;
};

export const isSubUnitByType = (unitType?: string | null): boolean => {
  return !!unitType && SUBUNIT_TYPES.includes(unitType);
};

export const isSubUnit = (
  entity: Partial<Pick<PartyEntity, 'type' | 'unitType'>> | null | undefined,
): boolean => {
  return isOrganization(entity) && isSubUnitByType(entity?.unitType);
};

/** Formats the name of a PartyEntity with formatDisplayName. */
export const formatEntityDisplayName = (
  entity: NamedEntity | null | undefined,
  reverseNameOrder?: boolean,
): string => {
  if (entity && isSystemUser(entity)) {
    return entity.name; // do not format system user name
  }
  return entity
    ? formatDisplayName({
        fullName: entity.name ?? '',
        type: isOrganization(entity) ? 'company' : 'person',
        reverseNameOrder,
      })
    : '';
};

/** The avatar type for a party. Persons and self-identified users are 'person'. */
export const getAvatarType = (
  entity: TypedEntity | null | undefined,
): 'person' | 'company' | 'system' => {
  if (isOrganization(entity)) {
    return 'company';
  } else if (isSystemUser(entity)) {
    return 'system';
  }
  return 'person';
};

/** The theme color for a party. System users have no color of their own and use the company color. */
export const getPartyColor = (entity: TypedEntity | null | undefined): 'person' | 'company' =>
  getAvatarType(entity) === 'person' ? 'person' : 'company';

export const formatOrgNr = (orgNo?: string | null): string | undefined => {
  return orgNo?.match(/.{1,3}/g)?.join(' ');
};

const stripWhitespace = (value: string): string => value.replace(/\s/g, '');

export const matchesOrgNr = (orgNo: string | null | undefined, searchString: string): boolean => {
  if (!orgNo) {
    return false;
  }
  return stripWhitespace(orgNo).includes(stripWhitespace(searchString));
};

export const getFormattedDateOfBirthLabel = (dateOfBirth?: string | null): string => {
  if (!dateOfBirth) {
    return '';
  }
  return `${t('common.date_of_birth')} ${formatDate(dateOfBirth)}`;
};

/** The label for an organization number, such as "Org.nr. 123 456 789". */
export const getOrgNrLabel = (orgNo: string): string =>
  `${t('common.org_nr')} ${formatOrgNr(orgNo)}`;

/**
 * The line shown under a party's name: date of birth for a person, organization number for an
 * organization, and the system user label for a system user.
 */
export const getPartySubtitle = (
  party: Partial<Pick<PartyEntity, 'type' | 'dateOfBirth' | 'organizationIdentifier'>>,
): string | undefined => {
  if (party.type === PartyType.Person) {
    return getFormattedDateOfBirthLabel(party.dateOfBirth);
  }
  if (party.organizationIdentifier) {
    return getOrgNrLabel(party.organizationIdentifier);
  }
  if (isSystemUser(party)) {
    return t('common.systemuser_lowercase');
  }
  return undefined;
};

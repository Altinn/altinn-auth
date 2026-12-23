import { describe, expect, it, vi } from 'vitest';

import { PartyType } from '@/dataObjects/dtos/Party';

import {
  formatEntityDisplayName,
  getAvatarType,
  getOrgNrLabel,
  getPartyColor,
  getPartySubtitle,
  isOrganization,
  isSubUnit,
  isSystemUser,
} from './reporteeUtils';

vi.mock('i18next', async (importOriginal) => ({
  ...(await importOriginal<object>()),
  t: (key: string) => key,
}));

describe('formatEntityDisplayName', () => {
  it('formats a party by its type', () => {
    expect(formatEntityDisplayName({ name: 'NORDMANN OLA', type: PartyType.Person })).toBe(
      'Nordmann Ola',
    );
    expect(formatEntityDisplayName({ name: 'TEST BEDRIFT AS', type: PartyType.Organization })).toBe(
      'Test Bedrift AS',
    );
  });

  it('leaves system user names as they are', () => {
    expect(formatEntityDisplayName({ name: 'SYSTEMBRUKER AS', type: PartyType.SystemUser })).toBe(
      'SYSTEMBRUKER AS',
    );
  });

  it('returns an empty string for a missing entity', () => {
    expect(formatEntityDisplayName(undefined)).toBe('');
    expect(formatEntityDisplayName(null)).toBe('');
  });
});

describe('getAvatarType', () => {
  it.each([
    [PartyType.Person, 'person'],
    [PartyType.SelfIdentified, 'person'],
    [PartyType.Organization, 'company'],
    [PartyType.SystemUser, 'system'],
  ])('gives %s the %s avatar', (type, expected) => {
    expect(getAvatarType({ type })).toBe(expected);
  });

  it('falls back to person for a missing party', () => {
    expect(getAvatarType(undefined)).toBe('person');
  });
});

describe('getPartyColor', () => {
  it.each([
    [PartyType.Person, 'person'],
    [PartyType.SelfIdentified, 'person'],
    [PartyType.Organization, 'company'],
    [PartyType.SystemUser, 'company'],
  ])('gives %s the %s color', (type, expected) => {
    expect(getPartyColor({ type })).toBe(expected);
  });

  it('falls back to person for a missing party', () => {
    expect(getPartyColor(null)).toBe('person');
  });
});

describe('party type checks', () => {
  it('recognizes organizations and system users', () => {
    expect(isOrganization({ type: PartyType.Organization })).toBe(true);
    expect(isOrganization({ type: PartyType.Person })).toBe(false);
    expect(isSystemUser({ type: PartyType.SystemUser })).toBe(true);
    expect(isSystemUser({ type: PartyType.Organization })).toBe(false);
    expect(isOrganization(undefined)).toBe(false);
    expect(isSystemUser(null)).toBe(false);
  });

  it('recognizes subunits by organization unit type', () => {
    expect(isSubUnit({ type: PartyType.Organization, unitType: 'BEDR' })).toBe(true);
    expect(isSubUnit({ type: PartyType.Organization, unitType: 'AS' })).toBe(false);
    expect(isSubUnit({ type: PartyType.Person, unitType: 'BEDR' })).toBe(false);
    expect(isSubUnit(undefined)).toBe(false);
  });
});

describe('getOrgNrLabel', () => {
  it('labels a formatted organization number', () => {
    expect(getOrgNrLabel('123456789')).toBe('common.org_nr 123 456 789');
  });
});

describe('getPartySubtitle', () => {
  it('is the date of birth for a person', () => {
    expect(getPartySubtitle({ type: PartyType.Person, dateOfBirth: '1990-01-31' })).toMatch(
      /^common\.date_of_birth /,
    );
  });

  it('is empty for a person without a date of birth', () => {
    expect(getPartySubtitle({ type: PartyType.Person })).toBe('');
  });

  it('is the organization number for an organization', () => {
    expect(
      getPartySubtitle({ type: PartyType.Organization, organizationIdentifier: '123456789' }),
    ).toBe('common.org_nr 123 456 789');
  });

  it('is the system user label for a system user', () => {
    expect(getPartySubtitle({ type: PartyType.SystemUser })).toBe('common.systemuser_lowercase');
  });

  it('is undefined for an organization without an organization number', () => {
    expect(getPartySubtitle({ type: PartyType.Organization })).toBeUndefined();
  });
});

import { useMemo, useState } from 'react';

import { PartyType } from '@/dataObjects/dtos/Party';
import { type PersonInput } from '@/rtk/features/connectionApi';

import { isPersonInputValid } from '../personIdentifierUtils';
import { useOrgLookup, type OrgLookup } from '../RecipientFields/useOrgLookup';

import type { Recipient, RecipientKind, SystemUserRecipient } from './recipient';

export interface RecipientForm {
  kind: RecipientKind;
  setKind: (kind: RecipientKind) => void;
  person: PersonInput;
  setPerson: (person: PersonInput) => void;
  orgLookup: OrgLookup;
  /*** The system user picked on the system user tab, or null while none is */
  systemUser: SystemUserRecipient | null;
  setSystemUser: (systemUser: SystemUserRecipient | null) => void;
  /**
   * The recipient the active tab currently describes, or null while it is incomplete.
   * This one value replaces the four separate validity expressions the flows used to carry.
   */
  recipient: Recipient | null;
}

export const useRecipientForm = ({
  initialKind,
  ownOrgNumber,
}: {
  /*** The tab the form starts on */
  initialKind: RecipientKind;
  /*** The organisation that may not be added to itself, when the flow has one */
  ownOrgNumber?: string;
}): RecipientForm => {
  const [kind, setKind] = useState<RecipientKind>(initialKind);
  const [person, setPerson] = useState<PersonInput>({ personIdentifier: '', lastName: '' });
  const orgLookup = useOrgLookup(ownOrgNumber);
  const [systemUser, setSystemUser] = useState<SystemUserRecipient | null>(null);

  const recipient = useMemo<Recipient | null>(() => {
    if (kind === PartyType.Person) {
      return isPersonInputValid(person)
        ? {
            kind: PartyType.Person,
            personIdentifier: person.personIdentifier.trim(),
            lastName: person.lastName.trim(),
          }
        : null;
    }
    if (kind === PartyType.SystemUser) {
      return systemUser ? { kind: PartyType.SystemUser, systemUser } : null;
    }
    return orgLookup.isValid && orgLookup.orgData
      ? { kind: PartyType.Organization, organization: orgLookup.orgData }
      : null;
  }, [kind, person, orgLookup.isValid, orgLookup.orgData, systemUser]);

  return {
    kind,
    setKind,
    person,
    setPerson,
    orgLookup,
    systemUser,
    setSystemUser,
    recipient,
  };
};

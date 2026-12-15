import type { ReactNode } from 'react';

import { PartyType, type PartyEntity } from '@/dataObjects/dtos/Party';
import type { AddRightHolderArgs } from '@/rtk/features/connectionApi';

/*** The party types a user can be added as. Self-identified users cannot be added */
export type RecipientKind = PartyType.Person | PartyType.Organization | PartyType.SystemUser;

/**
 * Which system users a system user tab lists. A standard system user is a right holder from the
 * start, and an agent system user is an agent, so each flow offers the opposite kind.
 */
export type SystemUserType = 'standard' | 'agent';

/**
 * A recipient the dialog can add, and what its submit button says while that tab is active.
 *
 * The own-organisation rule lives on the org member, so it cannot be set on a dialog that never
 * offers an organisation.
 */
export type RecipientOption =
  | {
      type: PartyType.Person;
      /*** Already translated */
      submitLabel: string;
    }
  | {
      type: PartyType.Organization;
      /*** Already translated */
      submitLabel: string;
      /*** The organisation that may not be added to itself */
      ownOrgNumber?: string;
      /*** Shown in place of any error when the org number typed is the one above */
      ownOrgWarning?: ReactNode;
    }
  | {
      type: PartyType.SystemUser;
      /*** Already translated */
      submitLabel: string;
      /*** The kind listed: 'agent' when adding right holders, 'standard' when adding agents */
      systemUserType: SystemUserType;
    };

export type OrgRecipientOption = Extract<RecipientOption, { type: PartyType.Organization }>;
export type SystemUserRecipientOption = Extract<RecipientOption, { type: PartyType.SystemUser }>;

/*** Someone who can be given access, once the form holds enough to identify them */
export type Recipient =
  | { kind: PartyType.Person; personIdentifier: string; lastName: string }
  | { kind: PartyType.Organization; organization: PartyEntity }
  | { kind: PartyType.SystemUser; systemUser: SystemUserRecipient };

/*** A system user picked on the system user tab. Its id is also its party uuid */
export interface SystemUserRecipient {
  id: string;
  name: string;
}

/*** The recipient's name as the form knows it: for a person, the last name that was typed */
export const recipientName = (recipient: Recipient): string => {
  switch (recipient.kind) {
    case PartyType.Person:
      return recipient.lastName;
    case PartyType.Organization:
      return recipient.organization.name;
    case PartyType.SystemUser:
      return recipient.systemUser.name;
  }
};

/**
 * connectionApi's addRightHolder takes either a person to look up or the uuid of a party that
 * already exists: an organisation, or a system user, whose id is its party uuid.
 */
export const toAddRightHolderArgs = (recipient: Recipient): AddRightHolderArgs => {
  switch (recipient.kind) {
    case PartyType.Person:
      return {
        personInput: {
          personIdentifier: recipient.personIdentifier,
          lastName: recipient.lastName,
        },
      };
    case PartyType.Organization:
      return { partyUuidToBeAdded: recipient.organization.id };
    case PartyType.SystemUser:
      return { partyUuidToBeAdded: recipient.systemUser.id };
  }
};

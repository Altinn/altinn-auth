import React from 'react';
import { useTranslation } from 'react-i18next';
import { DsButton, DsHeading, DsParagraph } from '@altinn/altinn-components';

import { PartyType } from '@/dataObjects/dtos/Party';

import { AmTabs } from '../AmTabs/AmTabs';
import { OrgLookupFields } from '../RecipientFields/OrgLookupFields';
import { PersonFields } from '../RecipientFields/PersonFields';
import { SystemUserFields } from '../RecipientFields/SystemUserFields';

import type {
  OrgRecipientOption,
  Recipient,
  RecipientKind,
  RecipientOption,
  SystemUserRecipientOption,
} from './recipient';
import { useRecipientForm } from './useRecipientForm';
import classes from './AddUserForm.module.css';

const TAB_LABEL: Record<RecipientKind, string> = {
  [PartyType.Person]: 'new_user_modal.person',
  [PartyType.Organization]: 'new_user_modal.organization',
  [PartyType.SystemUser]: 'new_user_modal.system_user',
};

export interface AddUserFormProps {
  /*** Rendered as the level 2 heading, so every add-user dialog is titled the same way */
  heading: string;
  /*** Given to the heading. The flow owns the dialog, so it wires the same id to aria-labelledby */
  headingId: string;
  /*** Shown under the heading, for flows that must say what adding the recipient leads to */
  description?: string;
  /**
   * Which recipients this form can take, in tab order. The first is selected, and a single kind
   * renders no tabs at all. Each carries its own submit label, so a kind cannot be offered without
   * one or labelled without being offered.
   */
  recipientKinds: readonly RecipientOption[];
  /**
   * Everything the flow does with the recipient: adding them as right holder, delegating, closing
   * its dialog, notifying the page. The flow reports its own failures, typically with
   * SubmitErrorAlert in children, and its progress through isSubmitting.
   */
  onSubmit: (recipient: Recipient) => void;
  /*** While true the fields and the button are disabled, and the button shows that it is working */
  isSubmitting: boolean;
  /*** ANDed with recipient validity, for flows whose payload reaches past the recipient */
  isSubmitDisabled?: boolean;
  /*** Called when another tab is picked, so the flow can clear an error about the previous one */
  onKindChange?: (kind: RecipientKind) => void;
  /*** Extra payload UI, rendered between the recipient fields and the submit button */
  children?: React.ReactNode;
}

/**
 * The heading, recipient tabs and fields shared by every "add a new user" flow, and the one submit
 * button. Submitting hands the flow the recipient once the active tab describes one completely.
 *
 * The form holds no dialog, only its heading. Flows render it inside their own, and unmount it
 * while that is closed so reopening gives a clean form.
 */
export const AddUserForm = ({
  heading,
  headingId,
  description,
  recipientKinds,
  onSubmit,
  isSubmitting,
  isSubmitDisabled,
  onKindChange,
  children,
}: AddUserFormProps) => {
  const { t } = useTranslation();
  const orgOption = recipientKinds.find(
    (option): option is OrgRecipientOption => option.type === PartyType.Organization,
  );
  const systemUserOption = recipientKinds.find(
    (option): option is SystemUserRecipientOption => option.type === PartyType.SystemUser,
  );
  const { recipient, person, setPerson, orgLookup, systemUser, setSystemUser, kind, setKind } =
    useRecipientForm({
      initialKind: recipientKinds[0].type,
      ownOrgNumber: orgOption?.ownOrgNumber,
    });

  const activeOption = recipientKinds.find((option) => option.type === kind) ?? recipientKinds[0];

  const canSubmit = !!recipient && !isSubmitDisabled && !isSubmitting;

  const submit = () => {
    if (recipient && canSubmit) {
      onSubmit(recipient);
    }
  };

  const fieldsFor = (kind: RecipientKind) => (
    <div className={classes.fields}>
      {kind === PartyType.Person && (
        <PersonFields
          value={person}
          onChange={setPerson}
          onSubmit={submit}
          disabled={isSubmitting}
        />
      )}
      {kind === PartyType.Organization && (
        <OrgLookupFields
          lookup={orgLookup}
          warning={orgLookup.isOwnOrg && orgOption?.ownOrgWarning}
          onSubmit={submit}
          disabled={isSubmitting}
        />
      )}
      {kind === PartyType.SystemUser && systemUserOption && (
        <SystemUserFields
          systemUserType={systemUserOption.systemUserType}
          value={systemUser}
          onChange={setSystemUser}
          disabled={isSubmitting}
        />
      )}
    </div>
  );

  return (
    <>
      <DsHeading
        data-size='xs'
        level={2}
        className={description ? classes.headingWithDescription : classes.heading}
        id={headingId}
      >
        {heading}
      </DsHeading>

      {description && (
        <DsParagraph
          data-size='sm'
          className={classes.description}
        >
          {description}
        </DsParagraph>
      )}

      {recipientKinds.length > 1 ? (
        <AmTabs
          value={kind}
          onChange={(value) => {
            setKind(value as RecipientKind);
            onKindChange?.(value as RecipientKind);
          }}
        >
          <AmTabs.List>
            {recipientKinds.map((option) => (
              <AmTabs.Tab
                key={option.type}
                value={option.type}
                label={t(TAB_LABEL[option.type])}
              />
            ))}
          </AmTabs.List>
          {recipientKinds.map((option) => (
            <AmTabs.Panel
              key={option.type}
              value={option.type}
            >
              {fieldsFor(option.type)}
            </AmTabs.Panel>
          ))}
        </AmTabs>
      ) : (
        fieldsFor(recipientKinds[0].type)
      )}

      {children}

      <DsButton
        className={classes.submit}
        onClick={submit}
        disabled={!canSubmit}
        loading={isSubmitting}
      >
        {activeOption.submitLabel}
      </DsButton>
    </>
  );
};

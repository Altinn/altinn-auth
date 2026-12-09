import type { Meta, StoryObj } from '@storybook/react-vite';
import { Provider } from 'react-redux';
import { RootProvider } from '@altinn/altinn-components';

import store from '@/rtk/app/store';
import { PartyType } from '@/dataObjects/dtos/Party';

import { PartyRepresentationProvider } from '../PartyRepresentationContext/PartyRepresentationContext';

import { DeleteUserModalContent } from './DeleteUserModalContent';
import {
  AGENT_ROLE_REASON,
  DeletionLevel,
  DeletionTarget,
  ER_ROLE_REASON,
  GUARDIANSHIP_ROLE_REASON,
  VIA_ROLE_REASON,
  getDeleteUserDialogModelFromStatus,
  type DeletionStatus,
  type NonDeletableReason,
} from './deletionModalUtils';

type DeleteUserModalStoryArgs = {
  target: DeletionTarget;
  level: DeletionLevel;
  nonDeletableReasons: NonDeletableReason[];
  isRolePermissionsLoading: boolean;
};

const allReasons: NonDeletableReason[] = [
  ER_ROLE_REASON,
  AGENT_ROLE_REASON,
  GUARDIANSHIP_ROLE_REASON,
  VIA_ROLE_REASON,
];

const mockViaParties = [
  {
    id: 'via-party-1-uuid',
    name: 'VIRKSOMHETEN AS',
    type: PartyType.Organization,
    unitType: 'AS',
    isDeleted: false,
  },
];

export default {
  title: 'Features/AMUI/DeleteUserModal',
  component: DeleteUserModalContent,
  args: {
    target: DeletionTarget.User,
    level: DeletionLevel.Full,
    nonDeletableReasons: [],
    isRolePermissionsLoading: false,
  },
  argTypes: {
    target: {
      control: { type: 'radio' },
      options: Object.values(DeletionTarget),
    },
    level: {
      control: { type: 'radio' },
      options: Object.values(DeletionLevel),
    },
    nonDeletableReasons: {
      control: { type: 'check' },
      options: allReasons,
    },
    isRolePermissionsLoading: {
      control: 'boolean',
    },
  },
  render: (args) => {
    const status: DeletionStatus = {
      target: args.target,
      level: args.level,
    };

    return (
      <Provider store={store}>
        <RootProvider>
          <PartyRepresentationProvider
            fromPartyUuid='123'
            toPartyUuid='456'
            actingPartyUuid='456'
          >
            <DeleteUserModalContent
              dialogModel={getDeleteUserDialogModelFromStatus({
                status,
                nonDeletableReasons: args.nonDeletableReasons,
              })}
              viaParties={mockViaParties}
              isRolePermissionsLoading={args.isRolePermissionsLoading}
              onClose={() => {}}
            />
          </PartyRepresentationProvider>
        </RootProvider>
      </Provider>
    );
  },
} as Meta;

export const Default: StoryObj<DeleteUserModalStoryArgs> = {
  args: {
    target: DeletionTarget.User,
    level: DeletionLevel.Full,
    nonDeletableReasons: [],
    isRolePermissionsLoading: false,
  },
};

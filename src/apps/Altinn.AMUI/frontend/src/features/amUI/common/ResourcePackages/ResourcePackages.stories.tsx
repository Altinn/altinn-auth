import type { Meta, StoryObj } from '@storybook/react-vite';
import { Provider } from 'react-redux';
import { RootProvider } from '@altinn/altinn-components';

import store from '@/rtk/app/store';

import { PartyRepresentationProvider } from '../PartyRepresentationContext/PartyRepresentationContext';

import { ResourcePackages } from './ResourcePackages';

const meta: Meta<typeof ResourcePackages> = {
  title: 'Features/AMUI/ResourcePackages',
  component: ResourcePackages,
  decorators: [
    (Story) => (
      <Provider store={store}>
        <RootProvider>
          <PartyRepresentationProvider
            fromPartyUuid='123'
            toPartyUuid='123'
            actingPartyUuid='123'
          >
            <Story />
          </PartyRepresentationProvider>
        </RootProvider>
      </Provider>
    ),
  ],
};

export default meta;

type Story = StoryObj<typeof ResourcePackages>;

export const Default: Story = {
  args: { resourceIdentifier: 'altinn_client_administration' },
};

export const NoPackages: Story = {
  args: { resourceIdentifier: 'not_in_any_package' },
};

// pomFixtures.ts
import { expect } from '@playwright/test';

import { ConsentPage, Language } from 'playwright/pages/consent/ConsentPage';
import { LanguageMenu } from 'playwright/pages/LanguageMenu';
import { LoginPage, logoutWithUser } from 'playwright/pages/LoginPage';
import { AccessManagementFrontPage } from 'playwright/pages/AccessManagementFrontPage';
import { SidebarNav } from 'playwright/pages/SidebarNav';
import { SystemUserPage } from 'playwright/pages/systemuser/SystemUserPage';
import { SystemUserConfirmPage } from 'playwright/pages/systemuser/SystemUserConfirmPage';
import { DelegationPage } from 'playwright/pages/profile/accessPackageDelegationPage';
import { AktorvalgHeader } from 'playwright/pages/AktorvalgHeader';
import { ClientDelegationPage } from 'playwright/pages/systemuser/ClientDelegation';
import { AccessibilityScanner } from 'playwright/accessibilityHelpers/accessibilityHelper';
import { KlientAdministrasjonPage } from 'playwright/pages/tilgangsstyring/KlientAdministrasjonPage';
import { InnstillingerPage } from 'playwright/pages/settings/InnstillingerPage';
import { ForespoerslerPage } from 'playwright/pages/requests/ForespoerslerPage';
import { MaskinportenPage } from 'playwright/pages/maskinporten/MaskinportenPage';
import { FullmaktsoversiktPage } from 'playwright/pages/fullmakter/FullmaktsoversiktPage';

import { apiFixture } from './apiFixture';

const defaultLang = Language.NB;

type Fixtures = {
  slowNetwork: void;
  closePhaseOutDialog: void;
  accessibilityScan: void;
  // The app language for the run (default NB). Page objects take this and read
  // their text selectors from the matching localization dictionary.
  language: Language;

  login: LoginPage;
  accessManagementFrontPage: AccessManagementFrontPage;
  sidebarNav: SidebarNav;
  languageMenu: LanguageMenu;
  systemUserPage: SystemUserPage;
  systemUserConfirmPage: SystemUserConfirmPage;
  logoutUser: logoutWithUser;
  runAccessibilityTest: AccessibilityScanner;
  delegation: DelegationPage;
  consentPage: ConsentPage;
  aktorvalgHeader: AktorvalgHeader;
  clientDelegationPage: ClientDelegationPage;
  klientAdministrasjonPage: KlientAdministrasjonPage;
  innstillingerPage: InnstillingerPage;
  forespoerslerPage: ForespoerslerPage;
  maskinportenPage: MaskinportenPage;
  fullmaktsoversiktPage: FullmaktsoversiktPage;
};

// Page objects on top of the api fixture, so LoginPage (and specs) get `api` too.
const test = apiFixture.extend<Fixtures>({
  accessibilityScan: [
    async ({ runAccessibilityTest }, use, testInfo) => {
      await use();
      if (testInfo.status === 'passed' && !runAccessibilityTest.scanned) {
        await runAccessibilityTest.scan('sluttside');
      }
    },
    { auto: true, timeout: 60_000 },
  ],
  // Simulate slow CI runner network: SLOW_NETWORK=1 yarn run env:TT02 <path>
  slowNetwork: [
    async ({ page }, use) => {
      if (process.env.SLOW_NETWORK) {
        const client = await page.context().newCDPSession(page);
        await client.send('Network.emulateNetworkConditions', {
          offline: false,
          downloadThroughput: (4 * 1024 * 1024) / 8,
          uploadThroughput: (2 * 1024 * 1024) / 8,
          latency: 50,
        });
      }
      await use();
    },
    { auto: true },
  ],
  // The Altinn 2 roles phase-out dialog on the landing page would block the tests
  closePhaseOutDialog: [
    async ({ page }, use) => {
      await page.context().addInitScript(() => {
        if (location.protocol.startsWith('http')) {
          localStorage.setItem('altinn2RolesPhaseOutDialogClosed', 'true');
        }
      });
      await use();
    },
    { auto: true },
  ],

  // NEW: language fixture (default NB, overridable via test.use or project/use)
  language: [defaultLang, { option: true }],

  login: async ({ page, api, language }, use) => {
    await use(new LoginPage(page, api, language));
  },
  accessManagementFrontPage: async ({ page, language }, use) => {
    await use(new AccessManagementFrontPage(page, language));
  },
  sidebarNav: async ({ page, language }, use) => {
    await use(new SidebarNav(page, language));
  },
  languageMenu: async ({ page }, use) => {
    await use(new LanguageMenu(page));
  },
  systemUserPage: async ({ page, language }, use) => {
    await use(new SystemUserPage(page, language));
  },
  systemUserConfirmPage: async ({ page, language }, use) => {
    await use(new SystemUserConfirmPage(page, language));
  },
  logoutUser: async ({ page }, use) => {
    await use(new logoutWithUser(page));
  },
  runAccessibilityTest: async ({ page }, use, testInfo) => {
    await use(new AccessibilityScanner(page, testInfo, process.env.UU_SCAN !== '0'));
  },
  delegation: async ({ page, language }, use) => {
    await use(new DelegationPage(page, language));
  },

  consentPage: async ({ page, language }, use) => {
    await use(new ConsentPage(page, language));
  },

  aktorvalgHeader: async ({ page, login }, use) => {
    await use(new AktorvalgHeader(page, login));
  },

  clientDelegationPage: async ({ page, language }, use) => {
    await use(new ClientDelegationPage(page, language));
  },

  klientAdministrasjonPage: async ({ page, language }, use) => {
    await use(new KlientAdministrasjonPage(page, language));
  },

  innstillingerPage: async ({ page, language }, use) => {
    await use(new InnstillingerPage(page, language));
  },

  forespoerslerPage: async ({ page, language }, use) => {
    await use(new ForespoerslerPage(page, language));
  },

  maskinportenPage: async ({ page, language }, use) => {
    await use(new MaskinportenPage(page, language));
  },

  fullmaktsoversiktPage: async ({ page, language }, use) => {
    await use(new FullmaktsoversiktPage(page, language));
  },
});

export { test, expect };

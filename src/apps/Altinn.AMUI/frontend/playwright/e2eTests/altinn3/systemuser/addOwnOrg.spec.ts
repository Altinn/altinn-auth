import { test, expect } from 'playwright/fixture/pomFixture';
import { TestdataApi } from 'playwright/util/TestdataApi';
import { pickRandom } from 'playwright/util/helper';

test.describe('Systembruker - Legg til egen organisasjon', () => {
  const vendorOrgNumber = '310547891';
  const systemUserOwner = {
    partyOrgNo: '314240545',
    managerPid: '02858098613',
    orgName: 'Elegant Lett Tiger AS',
  };
  const accessPackageApiName = pickRandom(['jordbruk', 'motorvognavgift', 'pensjon']);
  const accessPackageUrn = `urn:altinn:accesspackage:${accessPackageApiName}`;

  // Clients of "partyOrgNo"; beforeEach delegates the chosen access package from each of them
  const clients = [
    { orgNo: '310629499', managerPid: '03878497650', orgName: 'Allslags Kompatibel Tiger AS' },
    { orgNo: '310349070', managerPid: '16926997746', orgName: 'Blomstrete Vrien Tiger AS' },
    { orgNo: '313089789', managerPid: '17906298724', orgName: 'Klok Spesiell Tiger AS' },
  ];

  let name: string;
  let systemId: string;
  let externalRef: string;
  let response: { confirmUrl: string; id: string };

  test.beforeEach(async ({ api }) => {
    name = '';
    name = `Playwright-e2e-${accessPackageApiName}-${Date.now()}`;
    externalRef = TestdataApi.generateExternalRef();

    await test.step(`Delegate ${accessPackageApiName} from each client`, async () => {
      for (const client of clients) {
        await api.connections.addPackageOrg(
          client.managerPid,
          client.orgNo,
          systemUserOwner.partyOrgNo,
          [accessPackageUrn],
        );
      }
    });

    systemId = await test.step('Create system with access package', async () => {
      return await api.systemUsers.createSystemInSystemregisterWithAccessPackages(
        vendorOrgNumber,
        name,
        [{ urn: accessPackageUrn }],
      );
    });

    response = await test.step('Create system user agent request', async () => {
      return await api.systemUsers.postClientDelegationAgentRequest(
        vendorOrgNumber,
        systemId,
        accessPackageApiName,
        systemUserOwner.partyOrgNo,
        externalRef,
      );
    });
  });

  test('Legg til din virksomhet', async ({
    page,
    login,
    accessManagementFrontPage,
    clientDelegationPage,
  }): Promise<void> => {
    await test.step('Navigate to confirmation page and approve request', async () => {
      await page.goto(response.confirmUrl);
      await login.loginNotChoosingActor(systemUserOwner.managerPid);
      await expect(clientDelegationPage.confirmButton).toBeVisible();
      await clientDelegationPage.confirmButton.click();
      await expect(login.loginButton).toBeVisible();
    });

    await test.step('Login and navigate to system user', async () => {
      await login.LoginToAccessManagement(systemUserOwner.managerPid);
      await login.selectActor(systemUserOwner.orgName);
      await accessManagementFrontPage.systemUserMenuLink.click();

      await expect(clientDelegationPage.systemUserLink(name)).toBeVisible();
      await clientDelegationPage.systemUserLink(name).click();
    });

    await test.step('Add all clients', async () => {
      await clientDelegationPage.addAllCustomers();
      await clientDelegationPage.confirmAndCloseButton.click();
    });

    await test.step('Verify clients are added', async () => {
      for (const { orgNo, orgName } of clients) {
        const formatted = `Org.nr. ${orgNo.slice(0, 3)} ${orgNo.slice(3, 6)} ${orgNo.slice(6)}`;
        await expect(clientDelegationPage.ownOrgHeading(orgName)).toBeVisible();
        await expect(clientDelegationPage.clientOrgNumber(orgName, formatted)).toBeVisible();
      }
    });

    await test.step('Add own org to system user', async () => {
      await clientDelegationPage.addOwnOrgButton.click();
    });

    await test.step('Verify own org is added', async () => {
      await expect(clientDelegationPage.ownOrgBadge).toBeVisible();
      await expect(clientDelegationPage.removeOwnOrgButton).toBeVisible();
      await expect(clientDelegationPage.ownOrgHeading(systemUserOwner.orgName)).toBeVisible();
      await expect(
        clientDelegationPage.ownOrgNumber(
          systemUserOwner.orgName,
          `Org.nr. ${systemUserOwner.partyOrgNo.slice(0, 3)} ${systemUserOwner.partyOrgNo.slice(3, 6)} ${systemUserOwner.partyOrgNo.slice(6)}`,
        ),
      ).toBeVisible();
    });

    await test.step('Remove own org via "Fjern fra systemtilgang" link', async () => {
      await clientDelegationPage.removeOwnOrgButton.click();
      await expect(clientDelegationPage.removeOwnOrgButton).not.toBeVisible();
      await expect(clientDelegationPage.addOwnOrgButton).toBeVisible();
    });

    await test.step('Delete system user and verify it is removed', async () => {
      await clientDelegationPage.deleteSystemUser(name);
    });
  });
  test.afterEach(async ({ api }) => {
    if (name) {
      await api.systemUsers.cleanUpSystemUsersForSystem(
        `${vendorOrgNumber}_${name}`,
        systemUserOwner.managerPid,
        systemUserOwner.partyOrgNo,
        true,
      );
      await api.systemUsers.deleteSystemInSystemRegister(vendorOrgNumber, name);
    }
  });
});

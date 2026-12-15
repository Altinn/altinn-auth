import { test, expect } from 'playwright/fixture/pomFixture';
import { TestdataApi } from 'playwright/util/TestdataApi';
import { LoginPage } from 'playwright/pages/LoginPage';
import { SystemUserPage } from 'playwright/pages/systemuser/SystemUserPage';
import { ClientDelegationPage } from 'playwright/pages/systemuser/ClientDelegation';

test.describe('Systembruker - Eskaler', () => {
  const vendorOrgNumber = '312591332';
  const systemuserOwnerOrg = '313084167';
  const regularUserPid = '09817897166'; // No accessManager privileges, may escalate requests
  const managerPid = '29849098304';
  const actorName = 'Ugjennomsiktig Usnobbet Ape';

  let name: string;
  let systemId: string;
  let externalRef: string;
  let response: { confirmUrl: string; id: string };

  test.beforeEach(async ({ api }) => {
    name = '';
    name = `Playwright-e2e-eskaler-${Date.now()}`;
    externalRef = TestdataApi.generateExternalRef();

    systemId = await test.step('Create system', async () => {
      return await api.systemUsers.createSystemInSystemregisterWithAccessPackages(
        vendorOrgNumber,
        name,
        [{ urn: 'urn:altinn:accesspackage:baerekraft' }],
        'https://example.com/',
        [
          { resource: [{ value: 'authentication-e2e-test', id: 'urn:altinn:resource' }] },
          { resource: [{ value: 'vegardtestressurs', id: 'urn:altinn:resource' }] },
        ],
      );
    });
    response = await test.step('Create system user request', async () => {
      return await api.systemUsers.postSystemuserRequest(
        vendorOrgNumber,
        externalRef,
        systemId,
        systemuserOwnerOrg,
        undefined,
        [
          { resource: [{ value: 'vegardtestressurs', id: 'urn:altinn:resource' }] },
          { resource: [{ value: 'authentication-e2e-test', id: 'urn:altinn:resource' }] },
        ],
        [{ urn: 'urn:altinn:accesspackage:baerekraft' }],
      );
    });
  });

  test('Eskaler Systembrukerforespørsel som "vanlig" bruker og godkjenn som daglig leder', async ({
    page,
    login,
    systemUserPage,
    browser,
    api,
    language,
    runAccessibilityTest,
  }): Promise<void> => {
    await test.step('Login as regular user, select actor and escalate request', async () => {
      await page.goto(response.confirmUrl);
      await login.loginNotChoosingActor(regularUserPid);
      await expect(systemUserPage.escalateConfirmButton).toBeVisible();
      await runAccessibilityTest.scan('systembruker-eskalering');
      await systemUserPage.escalateConfirmButton.click();
      await Promise.all([page.waitForLoadState('load'), systemUserPage.finish.click()]);
    });

    const managerContext = await browser.newContext();
    // closePhaseOutDialog-fixturen gjelder bare standardkonteksten
    await managerContext.addInitScript(() => {
      if (location.protocol.startsWith('http')) {
        localStorage.setItem('altinn2RolesPhaseOutDialogClosed', 'true');
      }
    });
    const managerPage = await managerContext.newPage();
    const managerLogin = new LoginPage(managerPage, api, language);
    const managerSystemUserPage = new SystemUserPage(managerPage, language);
    const managerClientDelegationPage = new ClientDelegationPage(managerPage, language);

    await test.step('Login as manager and choose reportee', async () => {
      await managerLogin.LoginToAccessManagement(managerPid);
      await managerLogin.selectActor(actorName);
    });

    await test.step('Find and approve escalated request', async () => {
      await managerSystemUserPage.requestsMenuItem.click();
      await managerSystemUserPage.requestLink(response.id).click();
      await expect(managerClientDelegationPage.confirmButton).toBeVisible();
      await runAccessibilityTest.scan('systembruker-eskalert-godkjenning', managerPage);
      await managerClientDelegationPage.confirmButton.click();
    });

    await test.step('Verify system user was created with proper rights', async () => {
      await managerClientDelegationPage.systemUserLink(name).click();
      await expect(managerPage.getByRole('button', { name: 'Bærekraft' })).toBeVisible();
      await expect(managerPage.getByRole('button', { name: 'vegardendetilende' })).toBeVisible();
      await expect(
        managerPage.getByRole('button', { name: 'authentication-e2e-test' }),
      ).toBeVisible();
    });

    await managerContext.close();
  });

  test.afterEach(async ({ api }) => {
    if (name) {
      await api.systemUsers.cleanUpSystemUsersForSystem(
        `${vendorOrgNumber}_${name}`,
        managerPid,
        systemuserOwnerOrg,
      );
      await api.systemUsers.deleteSystemInSystemRegister(vendorOrgNumber, name);
    }
  });
});

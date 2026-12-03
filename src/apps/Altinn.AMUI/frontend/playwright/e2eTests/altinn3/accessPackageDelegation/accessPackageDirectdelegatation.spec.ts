import type { ApiClient } from 'playwright/api-requests';
import { test } from 'playwright/fixture/pomFixture';

test.describe('Delegate access pacakge from Org-A(Avgiver) to Org-B(Rettighetshaver) ', () => {
  const avgiver = {
    pid: '04856996188',
    org: '310619086',
    orgName: 'SUBJEKTIV ELASTISK TIGER AS',
  };
  const rettighetshaver = { org: '213091492' };

  const removeRettighetshaver = async (api: ApiClient) => {
    try {
      await api.connections.deleteConnection(avgiver.pid, avgiver.org, [rettighetshaver.org]);
    } catch {
      /* ignore if nothing to clean */
    }
  };

  test.beforeEach(async ({ api }) => removeRettighetshaver(api));
  test.afterEach(async ({ api }) => removeRettighetshaver(api));

  test('Org-A delegates access package to Org-B', async ({
    delegation,
    login,
    aktorvalgHeader,
    accessManagementFrontPage,
  }) => {
    await test.step('Log in', async () => {
      // LoginToAccessManagement pins the app language (before login, via the
      // settings API) so selectors match regardless of the user's profile.
      await login.LoginToAccessManagement(avgiver.pid);
      await aktorvalgHeader.selectActorFromHeaderMenu(avgiver.orgName);
      await accessManagementFrontPage.goToUsers();
    });

    // Step 3: Add new user
    await test.step('Add new user', async () => {
      await delegation.addUser();
    });

    // Step 4: Add organization
    await test.step('Add organization', async () => {
      await delegation.addOrganization(rettighetshaver.org);
    });

    // Step 5: Grant access to multiple packages
    await test.step('Grant access to multiple packages', async () => {
      await delegation.grantAccessPkgNameDirect('Veitransport');
      await delegation.grantAccessPkgName('Byggesøknad');
      await delegation.grantAccessPkgNameDirect('Godkjenning av personell');
      await delegation.closeAccessModal();
    });

    // 4) Verify delegated packages for the current org / view
    await test.step('Verify delegated packages for the current org / view', async () => {
      await delegation.verifyDelegatedPackages([
        { areaName: 'Bygg, anlegg og eiendom', packageName: 'Byggesøknad' },
        { areaName: 'Oppvekst og utdanning', packageName: 'Godkjenning av personell' },
        { areaName: 'Transport og lagring', packageName: 'Veitransport' },
      ]);

      await delegation.verifyKeyRoleUserHasDelegatedPackages(
        'Sivilisert Trygg Tiger AS',
        'Moderne Analyse',
        [
          { areaName: 'Bygg, anlegg og eiendom', packageName: 'Byggesøknad' },
          { areaName: 'Oppvekst og utdanning', packageName: 'Godkjenning av personell' },
          { areaName: 'Transport og lagring', packageName: 'Veitransport' },
        ],
      );
    });

    await test.step('log out', async () => {
      await delegation.logoutFromBrukerflate();
    });
  });
});

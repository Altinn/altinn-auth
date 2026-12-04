using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Altinn.AccessManagement.Api.Enduser.Controllers;
using Altinn.AccessManagement.Api.Enduser.Models;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessManagement.Core.Models;
using Altinn.AccessManagement.Core.Services.Interfaces;
using Altinn.AccessManagement.TestUtils;
using Altinn.AccessManagement.TestUtils.Data;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessManagement.TestUtils.Mocks;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Altinn.Authorization.ProblemDetails;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Altinn.AccessManagement.Enduser.Api.Tests.Integration.Controllers;

public class ClientDelegationControllerTest
{
    public const string Route = "accessmanagement/api/v1/enduser/clientdelegations";

    #region GET accessmanagement/api/v1/enduser/clientdelegations/clients/my

    /// <summary>
    /// <see cref="ClientDelegationController.GetMyClients(List{Guid}?, AccessManagement.Api.Enduser.Models.PagingInput, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class GetMyClients : IClassFixture<ApiFixture>
    {
        public GetMyClients(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<GetMyClients>(db =>
            {
                var rightholderFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };

                var forretningsforerFromOkernBrlToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationOkernBorettslag.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.BusinessManager,
                };

                var forretningsforerFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.MainUnitNordis.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.BusinessManager,
                };

                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };
                var agentFromVerdiqToOrjan = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonOrjan,
                    RoleId = RoleConstants.Agent,
                };
                var agentFromNordisToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                var delegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var delegationToOrjan = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToOrjan.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var rppaula = db.RolePackages.FirstOrDefault(r => r.RoleId == RoleConstants.Accountant && r.PackageId == PackageConstants.AccountantWithSigningRights);
                var rporjan = db.RolePackages.FirstOrDefault(r => r.RoleId == RoleConstants.Accountant && r.PackageId == PackageConstants.AccountantWithoutSigningRights);
                var delegationPackageAccountantWithSigningRightsToPaula = new DelegationPackage()
                {
                    DelegationId = delegationToPaula.Id,
                    RolePackageId = rppaula.Id,
                    PackageId = PackageConstants.AccountantWithSigningRights,
                };
                var delegationPackageAccountantSalaryToPaula = new DelegationPackage()
                {
                    DelegationId = delegationToPaula.Id,
                    RolePackageId = rppaula.Id,
                    PackageId = PackageConstants.AccountantSalary,
                };

                var delegationPackageAccountantWithSigningRightsToOrjan = new DelegationPackage()
                {
                    DelegationId = delegationToOrjan.Id,
                    RolePackageId = rporjan.Id,
                    PackageId = PackageConstants.AccountantWithoutSigningRights,
                };

                var assignmentResourceAccountant = new AssignmentResource()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                var delegationResourceToPaula = new DelegationResource()
                {
                    DelegationId = delegationToPaula.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    AssignmentResourceId = assignmentResourceAccountant.Id,
                };

                db.Assignments.Add(rightholderFromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(forretningsforerFromOkernBrlToVerdiq);
                db.Assignments.Add(forretningsforerFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Assignments.Add(agentFromVerdiqToOrjan);
                db.Assignments.Add(agentFromNordisToPaula);

                db.Delegations.Add(delegationToPaula);
                db.Delegations.Add(delegationToOrjan);

                db.DelegationPackages.Add(delegationPackageAccountantWithSigningRightsToPaula);
                db.DelegationPackages.Add(delegationPackageAccountantWithSigningRightsToOrjan);
                db.DelegationPackages.Add(delegationPackageAccountantSalaryToPaula);
                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderFromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs,
                });

                db.AssignmentResources.Add(assignmentResourceAccountant);
                db.DelegationResources.Add(delegationResourceToPaula);

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", AuthzConstants.SCOPE_PORTAL_ENDUSER));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task ListMyClients_WithFilter_Returns200WithFilteredClients()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/my/clients?provider={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<MyClientDto>>(data);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Single(result.Items);
            Assert.NotEmpty(result.Items.FirstOrDefault().Clients);

            response = await client.GetAsync($"{Route}/my/clients?provider={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            result = JsonSerializer.Deserialize<PaginatedResult<MyClientDto>>(data);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Single(result.Items);
            Assert.Empty(result.Items.FirstOrDefault().Clients);
        }

        [Fact]
        public async Task ListMyClients_WithProviderFilterForProviderWithoutDelegations_Returns200WithEmptyClients()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/my/clients?provider={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<MyClientDto>>(data);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Single(result.Items);

            var nordis = result.Items.FirstOrDefault(p => p?.Provider?.Id == TestEntities.OrganizationNordisAS);
            Assert.NotNull(nordis);
            Assert.Empty(nordis.Clients);
        }

        [Fact]
        public async Task ListMyClients_WithoutFilter_Returns200WithAllProvidersAndClients()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/my/clients", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<MyClientDto>>(data);

            await Fixture.QueryDb(async db =>
            {
                var assignment = await db.Assignments.Where(a => a.ToId == TestEntities.PersonPaula).ToListAsync(TestContext.Current.CancellationToken);
                return;
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            Assert.Equal(2, result.Items.Count());
            var verdiq = result.Items.FirstOrDefault(p => p?.Provider?.Id == TestEntities.OrganizationVerdiqAS);
            var nordis = result.Items.FirstOrDefault(p => p?.Provider?.Id == TestEntities.OrganizationNordisAS);
            Assert.Empty(nordis.Clients);

            Assert.Single(verdiq.Clients);
            var verdiqClients = verdiq.Clients.FirstOrDefault();

            Assert.Single(verdiqClients.Access);
            var verdiqAccess = verdiqClients.Access.FirstOrDefault();

            Assert.Equal(2, verdiqAccess.Packages.Length);
            var verdiqPackageAccountantWithSigningRights = verdiqAccess.Packages.FirstOrDefault(p => p.Id == PackageConstants.AccountantWithSigningRights);
            var verdiqPackageAccountantSalary = verdiqAccess.Packages.FirstOrDefault(p => p.Id == PackageConstants.AccountantSalary);

            Assert.NotNull(verdiqPackageAccountantWithSigningRights);
            Assert.NotNull(verdiqPackageAccountantSalary);

            Assert.Equal(RoleConstants.Accountant.Id, verdiqAccess.Role.Id);
            Assert.Equal(PackageConstants.AccountantWithSigningRights, verdiqPackageAccountantWithSigningRights.Id);
            Assert.Equal(PackageConstants.AccountantSalary, verdiqPackageAccountantSalary.Id);

            Assert.Equal(TestEntities.OrganizationVerdiqAS.Id, verdiq.Provider.Id);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, verdiqClients.Client.Id);
        }
    }
    #endregion

    #region GET accessmanagement/api/v1/enduser/clientdelegations/my/clientproviders

    /// <summary>
    /// <see cref="ClientDelegationController.GetMyClientProviders(CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class GetMyClientProviders : IClassFixture<ApiFixture>
    {
        public GetMyClientProviders(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<GetMyClientProviders>(db =>
            {
                db.Assignments.Add(new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                });

                db.Assignments.Add(new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", AuthzConstants.SCOPE_PORTAL_ENDUSER));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task ListMyClientProviders_ForPersonWithAgentAssignments_Returns200WithAgentRolePopulated()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/my/clientproviders", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<AgentDto>>(data);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(2, result.Items.Count());
            Assert.All(result.Items, provider =>
            {
                var access = Assert.Single(provider.Access);
                Assert.NotNull(access.Role);
                Assert.Equal(RoleConstants.Agent.Id, access.Role.Id);
                Assert.Equal(RoleConstants.Agent.Entity.Code, access.Role.Code);
                Assert.Empty(access.Packages);
            });
        }
    }
    #endregion

    #region GET accessmanagement/api/v1/enduser/clientdelegations/clients

    /// <summary>
    /// <see cref="ClientDelegationController.GetClients(Guid, List{string}?, List{string}?, AccessManagement.Api.Enduser.Models.PagingInput, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class GetClients : IClassFixture<ApiFixture>
    {
        public GetClients(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<GetClients>(db =>
            {
                var rightholderfromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };

                var forretningsforerFromOkernBrlToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationOkernBorettslag.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.BusinessManager,
                };

                var forretningsforerNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.MainUnitNordis.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.BusinessManager,
                };

                var forretningsforerFromNufToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNufExampleNUF.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.BusinessManager,
                };

                var agentFromPaulaToNordis = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(forretningsforerFromOkernBrlToVerdiq);
                db.Assignments.Add(forretningsforerNordisToVerdiq);
                db.Assignments.Add(forretningsforerFromNufToVerdiq);
                db.Assignments.Add(agentFromPaulaToNordis);

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs,
                });

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Agriculture,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim("scope", AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task ListClient_ForOrganizationMissingPartyParam_Returns403Forbidden()
        {
            var client = CreateClient();

            var result = await client.GetAsync($"{Route}/clients", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, result.StatusCode);
        }

        [Fact]
        public async Task ListClient_ForOrganizationWithCCR_Returns200WithAccountantConnectionPackages()
        {
            var rolepkgs = new List<RolePackage>();
            await Fixture.QueryDb(async db =>
            {
                rolepkgs = await db.RolePackages
                    .Where(rp => rp.RoleId == RoleConstants.Accountant.Id)
                    .ToListAsync();

                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(data);

            var connection = result.Items.SelectMany(p => p.Access).FirstOrDefault(a => a.Role.Id == RoleConstants.Accountant);
            Assert.NotNull(connection);
            Assert.Equal(RoleConstants.Accountant.Id, connection.Role.Id);
            foreach (var rolePkg in rolepkgs)
            {
                Assert.Contains(rolePkg.PackageId, connection.Packages.Select(p => p.Id));
            }
        }

        [Fact]
        public async Task ListClient_ForOrganizationWithRightholderFilter_Returns200WithRightholderFilteredClients()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&roles=rettighetshaver", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(data);
            Assert.NotEmpty(result.Items);
            foreach (var item in result.Items)
            {
                Assert.NotEmpty(item.Access);
                foreach (var role in item.Access)
                {
                    Assert.Equal(RoleConstants.Rightholder.Id, role.Role.Id);
                }
            }
        }

        [Fact]
        public async Task ListClient_ForOrganizationWithRightholderAssignment_Returns200WithRightholderClientAndCustomsPackage()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(data);

            var connection = result.Items.FirstOrDefault(p => p.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.NotNull(connection);
            Assert.Equal(connection.Client.Id, TestEntities.OrganizationNordisAS.Id);

            var access = connection.Access.FirstOrDefault(a => a.Role.Id == RoleConstants.Rightholder);
            Assert.NotNull(access);
            Assert.Equal(RoleConstants.Rightholder.Id, access.Role.Id);

            var customsPackage = access.Packages.FirstOrDefault(p => p.Id == PackageConstants.Customs.Id);
            Assert.NotNull(customsPackage);
            Assert.Equal(PackageConstants.Customs.Id, customsPackage.Id);
            Assert.Equal(PackageConstants.Customs.Entity.Urn, customsPackage.Urn);
            Assert.Equal(PackageConstants.Customs.Entity.AreaId, customsPackage.AreaId);
        }

        [Fact]
        public async Task ListClient_ForOrganizationWithForretningsforerFilter_Returns200WithBusinessManagerFilteredClients()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&roles=forretningsforer", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(data);

            Assert.NotEmpty(result.Items);

            var mainUnitNordis = result.Items.FirstOrDefault(c => c.Client.Id == TestEntities.MainUnitNordis);
            Assert.NotNull(mainUnitNordis);
            var mainUnitNordisAccess = mainUnitNordis.Access.FirstOrDefault(r => r.Role.Id == RoleConstants.BusinessManager);
            Assert.NotNull(mainUnitNordisAccess);
            Assert.Empty(mainUnitNordisAccess.Packages);

            var organizationOkernBorettslag = result.Items.FirstOrDefault(c => c.Client.Id == TestEntities.OrganizationOkernBorettslag);
            Assert.NotNull(organizationOkernBorettslag);
            var organizationOkernBorettslagAccess = organizationOkernBorettslag.Access.FirstOrDefault(r => r.Role.Id == RoleConstants.BusinessManager);
            Assert.NotNull(organizationOkernBorettslagAccess);
            Assert.Contains(organizationOkernBorettslagAccess.Packages, package =>
            {
                return package.Id == PackageConstants.BusinessManagerRealEstate;
            });
        }

        [Fact]
        public async Task ListClient_ForBusinessManagerWithNufClient_ReturnsNufPackagesOnly()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&roles=forretningsforer", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(data);

            Assert.NotEmpty(result.Items);

            // NUF client should have the NUF-specific packages
            var nufClient = result.Items.FirstOrDefault(c => c.Client.Id == TestEntities.OrganizationNufExampleNUF);
            Assert.NotNull(nufClient);
            var nufClientAccess = nufClient.Access.FirstOrDefault(r => r.Role.Id == RoleConstants.BusinessManager);
            Assert.NotNull(nufClientAccess);
            Assert.Contains(nufClientAccess.Packages, package => package.Id == PackageConstants.ServicesNUF);
            Assert.Contains(nufClientAccess.Packages, package => package.Id == PackageConstants.BusinessTax);
            Assert.Contains(nufClientAccess.Packages, package => package.Id == PackageConstants.TaxBase);
            Assert.Contains(nufClientAccess.Packages, package => package.Id == PackageConstants.ValueAddedTax);
            Assert.Contains(nufClientAccess.Packages, package => package.Id == PackageConstants.SpecialTaxes);
            Assert.Contains(nufClientAccess.Packages, package => package.Id == PackageConstants.ClaimsPaymentsAndEnforcement);
            Assert.Contains(nufClientAccess.Packages, package => package.Id == PackageConstants.AOrderSystem);
            Assert.Contains(nufClientAccess.Packages, package => package.Id == PackageConstants.SalarySpecialCategory);
            Assert.Contains(nufClientAccess.Packages, package => package.Id == PackageConstants.OppgiNaermesteLeder);
            Assert.Contains(nufClientAccess.Packages, package => package.Id == PackageConstants.StatisticsReporting);

            // Non-NUF clients (BRL, BEDR) should NOT have the NUF-specific packages
            var brlClient = result.Items.FirstOrDefault(c => c.Client.Id == TestEntities.OrganizationOkernBorettslag);
            Assert.NotNull(brlClient);
            var brlClientAccess = brlClient.Access.FirstOrDefault(r => r.Role.Id == RoleConstants.BusinessManager);
            Assert.NotNull(brlClientAccess);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.ServicesNUF);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.BusinessAndAccessManagementNUF);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.BusinessTax);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.TaxBase);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.ValueAddedTax);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.SpecialTaxes);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.ClaimsPaymentsAndEnforcement);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.AOrderSystem);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.SalarySpecialCategory);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.OppgiNaermesteLeder);
            Assert.DoesNotContain(brlClientAccess.Packages, package => package.Id == PackageConstants.StatisticsReporting);

            var bedrClient = result.Items.FirstOrDefault(c => c.Client.Id == TestEntities.MainUnitNordis);
            Assert.NotNull(bedrClient);
            var bedrClientAccess = bedrClient.Access.FirstOrDefault(r => r.Role.Id == RoleConstants.BusinessManager);
            Assert.NotNull(bedrClientAccess);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.ServicesNUF);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.BusinessAndAccessManagementNUF);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.BusinessTax);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.TaxBase);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.ValueAddedTax);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.SpecialTaxes);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.ClaimsPaymentsAndEnforcement);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.AOrderSystem);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.SalarySpecialCategory);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.OppgiNaermesteLeder);
            Assert.DoesNotContain(bedrClientAccess.Packages, package => package.Id == PackageConstants.StatisticsReporting);
        }

        [Fact]
        public async Task ListClient_WithPackagesFilterOnVariantScopedRolePackage_Returns200WithoutVariantMismatchedClients()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&packages={PackageConstants.BusinessManagerRealEstate.Entity.Urn}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(data);

            // The BEDR and NUF clients relate to the package only through role packages scoped
            // to the ESEK and BRL variants, so the filter must not select them.
            Assert.DoesNotContain(result.Items, c => c.Client.Id == TestEntities.MainUnitNordis.Id);
            Assert.DoesNotContain(result.Items, c => c.Client.Id == TestEntities.OrganizationNufExampleNUF.Id);

            // The BRL client holds the package through the variant scoped role package and is
            // returned carrying it.
            var brlClient = Assert.Single(result.Items);
            Assert.Equal(TestEntities.OrganizationOkernBorettslag.Id, brlClient.Client.Id);

            var businessManagerAccess = Assert.Single(brlClient.Access);
            Assert.Equal(RoleConstants.BusinessManager.Id, businessManagerAccess.Role.Id);

            var package = Assert.Single(businessManagerAccess.Packages);
            Assert.Equal(PackageConstants.BusinessManagerRealEstate.Id, package.Id);
        }
    }
    #endregion

    #region GET accessmanagement/api/v1/enduser/clientdelegations/agents

    /// <summary>
    /// <see cref="ClientDelegationController.GetAgents(Guid, AccessManagement.Api.Enduser.Models.PagingInput, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class GetAgents : IClassFixture<ApiFixture>
    {
        public GetAgents(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<GetAgents>(db =>
            {
                var rightholderfromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };
                var agentFromPaulaToNordis = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromPaulaToNordis);

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs,
                });

                db.SaveChanges();
            });
        }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim("scope", AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        public ApiFixture Fixture { get; }

        [Fact]
        public async Task ListAgents_ForOrganizationMissingPartyParam_Returns403Forbidden()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/agents", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task ListAgent_ForPersonWithAgentAssignment_Returns200WithAgentConnection()
        {
            var client = CreateClient();
            var response = await client.GetAsync($"{Route}/agents?party={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<AgentDto>>(data);

            var connection = result.Items.FirstOrDefault(p => p.Agent.Id == TestEntities.PersonPaula);
            Assert.NotNull(connection);
            Assert.Equal(TestEntities.PersonPaula.Id, connection.Agent.Id);

            var access = connection.Access.FirstOrDefault(r => r.Role.Id == RoleConstants.Agent);
            Assert.NotNull(access);
            Assert.Empty(access.Packages);
        }

        [Fact]
        public async Task ListAgent_ForPersonWithAgentAssignmentToAnotherOrganization_Returns200WithoutAgentForOtherOrganization()
        {
            var client = CreateClient();
            var response = await client.GetAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<AgentDto>>(data);

            var connection = result.Items.FirstOrDefault(p => p.Agent.Id == TestEntities.PersonPaula);
            Assert.Null(connection);
        }

        [Fact]
        public async Task ListAgent_ForNoAgentAssignment_Returns200WithoutUnrelatedAgent()
        {
            var client = CreateClient();
            var response = await client.GetAsync($"{Route}/agents?party={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<AgentDto>>(data);

            var connection = result.Items.FirstOrDefault(p => p.Agent.Id == TestEntities.PersonOrjan);
            Assert.Null(connection);
        }
    }
    #endregion

    #region POST accessmanagement/api/v1/enduser/clientdelegations/agents

    /// <summary>
    /// <see cref="ClientDelegationController.AddAgent(Guid, Guid?, AccessManagement.Api.Enduser.Models.PersonInput?, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class AddAgent : IClassFixture<ApiFixture>
    {
        public AddAgent(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.ConfigureServices(services =>
            {
                services.AddSingleton<IUserProfileLookupService, UserProfileLookupServiceMock>();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ}"));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task AddAgent_NotPermittedEntityType_Returns400WhenEntityTypeDisallowed()
        {
            // Try to add organization as agent
            var client = CreateClient();
            var response = await client.PostAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.OrganizationNordisAS}", null, TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);

            // Ensure proper error returned
            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.DisallowedEntityType.ErrorCode, error.ErrorCode);
                Assert.Contains("$QUERY/to", error.Paths);
            });
        }

        [Fact]
        public async Task AddAgent_WithUnknownTo_Returns400WithToQueryPointer()
        {
            var client = CreateClient();
            var response = await client.PostAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&to={Guid.NewGuid()}", null, TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);

            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.EntityNotExists.ErrorCode, error.ErrorCode);
                Assert.Contains("QUERY/to", error.Paths);
                Assert.DoesNotContain("QUERY/agent", error.Paths);
            });
        }

        [Fact]
        public async Task AddAgent_NotPermittedEntityTypeStandardSystemUser_Returns400WhenStandardSystemUserDisallowed()
        {
            // Try to add organization as agent
            var client = CreateClient();
            var response = await client.PostAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.SystemUserStandard}", null, TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);

            // Ensure proper error returned
            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.DisallowedEntityType.ErrorCode, error.ErrorCode);
            });
        }

        [Fact]
        public async Task AddAgent_PermittedEntityTypeAgentSystemUser_Returns200AndAddsAgentSystemUser()
        {
            // Try to add organization as agent
            var client = CreateClient();
            var response = await client.PostAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.SystemUserClient}", null, TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var getAgents = await client.GetAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var getAgentsData = await getAgents.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<AgentDto>>(getAgentsData);

            var agent = result.Items.FirstOrDefault(p => p.Agent.Id == TestEntities.SystemUserClient);
            Assert.NotNull(agent);
        }

        [Fact]
        public async Task AddAgent_PermittedEntityTypePerson_Returns400WhenReceiversDead()
        {
            // Try to add organization as agent
            var client = CreateClient();

            PersonInput personInput = new() { PersonIdentifier = TestEntities.PersonMargit.Entity.PersonIdentifier, LastName = "BØRSTAD" };
            StringContent content = new(JsonSerializer.Serialize(personInput), Encoding.UTF8, "application/json");

            var response = await client.PostAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}", content, TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            AltinnValidationProblemDetails result = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            Assert.NotNull(result);
            Assert.Single(result.Errors);
            Assert.Equal("AM.VLD-00034", result.Errors.First().ErrorCode.ToString());
            string extendedinfo = result.Errors.First().Extensions["personInput"]?.ToString();
            Assert.Equal("Person not available for delegation (deceased).", extendedinfo);
        }
    }

    #endregion

    #region DELETE accessmanagement/api/v1/enduser/clientdelegations/agents

    /// <summary>
    /// <see cref="ClientDelegationController.RemoveAgent(Guid, Guid, bool, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DeleteAgent : IClassFixture<ApiFixture>
    {
        public DeleteAgent(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteAgent>(db =>
            {
                var rightholderfromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };
                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs.Id,
                });

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.ExplicitServiceDelegation.Id,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task RemoveAgentWithExistingDelegations_WithCascadeFalse_Returns400WhenDelegationHasActiveConnections()
        {
            // Create Delegation
            var client = CreateClient();
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            // Verify Delegation exists
            var getDelegationsToAgent = await client.GetAsync($"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.PersonPaula}", TestContext.Current.CancellationToken);
            var delegationsToAgentPayload = await getDelegationsToAgent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var delegationToAgentResult = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(delegationsToAgentPayload);

            Assert.NotEmpty(delegationToAgentResult.Items);

            // Delete Delegation without cascade
            var deleteResponse = await client.DeleteAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.PersonPaula}&cascade=false", TestContext.Current.CancellationToken);
            var deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, deleteResponse.StatusCode);

            // Ensure proper error returned
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(deleteResponsePayload);
            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.DelegationHasActiveConnections.ErrorCode, error.ErrorCode);
            });

            // Delete with cascade true
            deleteResponse = await client.DeleteAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.PersonPaula}&cascade=true", TestContext.Current.CancellationToken);
            deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

            // Ensure Agent is deleted
            var getAgents = await client.GetAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}", TestContext.Current.CancellationToken);
            var getAgentsPayload = await getAgents.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var agentResult = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(getAgentsPayload);

            Assert.Equal(HttpStatusCode.OK, getAgents.StatusCode);
            Assert.Empty(agentResult.Items);
        }
    }

    /// <summary>
    /// <see cref="ClientDelegationController.RemoveAgent(Guid, Guid, bool, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DeleteAgentWithDelegatedResources : IClassFixture<ApiFixture>
    {
        public DeleteAgentWithDelegatedResources(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteAgentWithDelegatedResources>(db =>
            {
                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };

                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                var delegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var assignmentResourceAccountant = new AssignmentResource()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                var delegationResourceToPaula = new DelegationResource()
                {
                    DelegationId = delegationToPaula.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    AssignmentResourceId = assignmentResourceAccountant.Id,
                };

                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Delegations.Add(delegationToPaula);
                db.AssignmentResources.Add(assignmentResourceAccountant);
                db.DelegationResources.Add(delegationResourceToPaula);

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task RemoveAgentWithResourceOnlyDelegation_WithCascadeFalse_Returns400WhenDelegationHasActiveConnections()
        {
            var client = CreateClient();

            // Delete agent without cascade while a delegation with only resources exists
            var deleteResponse = await client.DeleteAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.PersonPaula}&cascade=false", TestContext.Current.CancellationToken);
            var deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, deleteResponse.StatusCode);

            // Ensure proper error returned
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(deleteResponsePayload);
            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.DelegationHasActiveConnections.ErrorCode, error.ErrorCode);
            });

            // Delete with cascade true removes agent, delegation and delegated resources
            deleteResponse = await client.DeleteAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.PersonPaula}&cascade=true", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

            await Fixture.QueryDb(static async db =>
            {
                var delegations = await db.Delegations
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);
                Assert.Empty(delegations);

                var delegationResources = await db.DelegationResources.ToListAsync(TestContext.Current.CancellationToken);
                Assert.Empty(delegationResources);
            });
        }
    }
    #endregion

    #region DELETE accessmanagement/api/v1/enduser/clientdelegations/agents/clients

    /// <summary>
    /// <see cref="ClientDelegationController.RemoveAgentsClient(Guid, Guid, Guid, bool, CancellationToken)/>
    /// </summary>
    [IntegrationTest]
    public class RemoveAnAgentsClient : IClassFixture<ApiFixture>
    {
        public RemoveAnAgentsClient(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<RemoveAnAgentsClient>(db =>
            {
                var rightholderfromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };
                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                var agentFromVerdiqToOrjan = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonOrjan,
                    RoleId = RoleConstants.Agent,
                };

                var assignmentPackageCustomsFromNordisToVerdiq = new AssignmentPackage()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs.Id,
                };

                var assignmentPackageExplicitServiceDelegationFromNordisToVerdiq = new AssignmentPackage()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.ExplicitServiceDelegation.Id,
                };

                var delegationFromNordisToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = rightholderfromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var delegationFromNordisToOrjan = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = rightholderfromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToOrjan.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var delegationPackageFromNordisToPaula = new DelegationPackage()
                {
                    AssignmentPackageId = assignmentPackageCustomsFromNordisToVerdiq.Id,
                    DelegationId = delegationFromNordisToPaula.Id,
                    PackageId = PackageConstants.Customs.Id,
                };

                var delegationPackageFromNordisToOrjan = new DelegationPackage()
                {
                    AssignmentPackageId = assignmentPackageExplicitServiceDelegationFromNordisToVerdiq.Id,
                    DelegationId = delegationFromNordisToOrjan.Id,
                    PackageId = PackageConstants.ExplicitServiceDelegation.Id,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Assignments.Add(agentFromVerdiqToOrjan);

                db.AssignmentPackages.Add(assignmentPackageCustomsFromNordisToVerdiq);
                db.AssignmentPackages.Add(assignmentPackageExplicitServiceDelegationFromNordisToVerdiq);

                db.Delegations.Add(delegationFromNordisToPaula);
                db.Delegations.Add(delegationFromNordisToOrjan);

                db.DelegationPackages.Add(delegationPackageFromNordisToPaula);
                db.DelegationPackages.Add(delegationPackageFromNordisToOrjan);

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task RemoveAgentsClientWithExistingDelegations_WithCascadeFalse_Returns400WhenDelegationHasActiveConnections()
        {
            // Create Delegation
            var client = CreateClient();
            var response = await client.DeleteAsync($"{Route}/agents/clients?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            // Ensure proper error returned
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);
            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.DelegationHasActiveConnections.ErrorCode, error.ErrorCode);
            });
        }

        [Fact]
        public async Task RemoveAgentsClientWithExistingDelegations_WithCascadeTrue_Returns200Ok()
        {
            // Create Delegation
            var client = CreateClient();

            // Ensure delegation exists
            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .Where(a => a.To.ToId == TestEntities.PersonOrjan)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.NotNull(delegation);
            });

            var response = await client.DeleteAsync($"{Route}/agents/clients?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonOrjan}&cascade=true", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

            // Ensure delegation has been deleted.
            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .Where(a => a.To.ToId == TestEntities.PersonOrjan)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.Null(delegation);
            });
        }
    }

    /// <summary>
    /// <see cref="ClientDelegationController.RemoveAgentsClient(Guid, Guid, Guid, bool, CancellationToken)"/>
    /// The client holds two assignments towards the facilitator (an ER role and a rightholder assignment), so the agent has one delegation per role.
    /// </summary>
    [IntegrationTest]
    public class RemoveAnAgentsClientWithClientAssignmentsAcrossRoles : IClassFixture<ApiFixture>
    {
        public RemoveAnAgentsClientWithClientAssignmentsAcrossRoles(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<RemoveAnAgentsClientWithClientAssignmentsAcrossRoles>(db =>
            {
                var rightholderFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };

                var agentFromVerdiqToOrjan = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonOrjan,
                    RoleId = RoleConstants.Agent,
                };

                var assignmentPackageCustoms = new AssignmentPackage()
                {
                    AssignmentId = rightholderFromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs.Id,
                };

                var rolePackage = db.RolePackages.FirstOrDefault(r => r.RoleId == RoleConstants.Accountant && r.PackageId == PackageConstants.AccountantWithSigningRights);

                var rightholderDelegationToOrjan = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = rightholderFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToOrjan.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var accountantDelegationToOrjan = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToOrjan.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                db.Assignments.Add(rightholderFromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToOrjan);
                db.AssignmentPackages.Add(assignmentPackageCustoms);
                db.Delegations.Add(rightholderDelegationToOrjan);
                db.Delegations.Add(accountantDelegationToOrjan);
                db.DelegationPackages.Add(new()
                {
                    DelegationId = rightholderDelegationToOrjan.Id,
                    AssignmentPackageId = assignmentPackageCustoms.Id,
                    PackageId = PackageConstants.Customs.Id,
                });
                db.DelegationPackages.Add(new()
                {
                    DelegationId = accountantDelegationToOrjan.Id,
                    RolePackageId = rolePackage.Id,
                    PackageId = PackageConstants.AccountantWithSigningRights.Id,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task RemoveAgentsClientWithDelegationsAcrossRoles_WithCascadeTrue_Returns204AndRemovesAllDelegations()
        {
            var client = CreateClient();

            // Ensure one delegation per client role exists
            await Fixture.QueryDb(static async db =>
            {
                var delegations = await db.Delegations
                    .Where(d => d.From.FromId == TestEntities.OrganizationNordisAS.Id && d.To.ToId == TestEntities.PersonOrjan.Id && d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);

                Assert.Equal(2, delegations.Count);
            });

            var response = await client.DeleteAsync($"{Route}/agents/clients?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonOrjan}&cascade=true", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

            // Ensure both delegations have been deleted.
            await Fixture.QueryDb(static async db =>
            {
                var delegations = await db.Delegations
                    .Where(d => d.From.FromId == TestEntities.OrganizationNordisAS.Id && d.To.ToId == TestEntities.PersonOrjan.Id && d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);

                Assert.Empty(delegations);
            });
        }
    }
    #endregion

    #region GET accessmanagement/api/v1/enduser/clientdelegations/clients/accesspackages

    /// <summary>
    /// <see cref="ClientDelegationController.GetDelegatedAccessPackagesFromClientsViaParty(Guid, Guid, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class GetDelegatedAccessPackagesFromClients : IClassFixture<ApiFixture>
    {
        public GetDelegatedAccessPackagesFromClients(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<GetDelegatedAccessPackagesFromClients>(db =>
            {
                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };

                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                var delegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var rolePackageAccountant = db.RolePackages.FirstOrDefault(r => r.RoleId == RoleConstants.Accountant && r.PackageId == PackageConstants.AccountantWithSigningRights);

                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Delegations.Add(delegationToPaula);
                db.DelegationPackages.Add(new()
                {
                    DelegationId = delegationToPaula.Id,
                    RolePackageId = rolePackageAccountant.Id,
                    PackageId = PackageConstants.AccountantWithSigningRights,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task GetDelegatedAccessPackagesFromClients_WithDelegationToAgent_Returns200WithAgentAddedAtFromAgentAssignment()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients/accesspackages?party={TestEntities.OrganizationVerdiqAS.Id}&from={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<AgentDto>>(data);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var agent = Assert.Single(result.Items);
            Assert.Equal(TestEntities.PersonPaula.Id, agent.Agent.Id);

            var access = Assert.Single(agent.Access);
            Assert.Equal(RoleConstants.Accountant.Id, access.Role.Id);
            Assert.Equal(PackageConstants.AccountantWithSigningRights.Entity.Urn, Assert.Single(access.Packages).Urn);

            await Fixture.QueryDb(async db =>
            {
                var agentAssignment = await db.Assignments.SingleAsync(a => a.FromId == TestEntities.OrganizationVerdiqAS.Id && a.ToId == TestEntities.PersonPaula && a.RoleId == RoleConstants.Agent, TestContext.Current.CancellationToken);
                var agentEntity = await db.Entities.SingleAsync(e => e.Id == TestEntities.PersonPaula, TestContext.Current.CancellationToken);

                Assert.Equal(agentAssignment.Audit_ValidFrom, agent.AgentAddedAt);
                Assert.NotEqual(agentEntity.Audit_ValidFrom, agent.AgentAddedAt);
            });
        }
    }
    #endregion

    #region GET accessmanagement/api/v1/enduser/clientdelegations/agents/accesspackages
    #endregion

    #region POST accessmanagement/api/v1/enduser/clientdelegations/agents/accesspackages

    /// <summary>
    /// <see cref="ClientDelegationController.DelegateAccessPackageToAgent(Guid, Guid, Guid, DelegationBatchInputDto, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DelegateAccessPackageToAgentWithAgentRole : IClassFixture<ApiFixture>
    {
        public DelegateAccessPackageToAgentWithAgentRole(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DelegateAccessPackageToAgentWithAgentRole>(db =>
            {
                var rightholderfromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };
                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs.Id,
                });

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.ExplicitServiceDelegation.Id,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task DelegateAccessPackageToAgent_WithValidInput_Returns200WithDelegationResult()
        {
            var client = CreateClient();

            var delegationResult = await ShouldDelegateSuccessfully(client);

            // Assert that changes were actually applied.
            Assert.NotEmpty(delegationResult);
            Assert.True(delegationResult.All(d => d.Changed));

            delegationResult = await ShouldDelegateSuccessfully(client);

            // Assert that no changes were applied.
            Assert.NotEmpty(delegationResult);
            Assert.False(delegationResult.All(d => d.Changed));

            var getDelegationsToAgent = await client.GetAsync($"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.PersonPaula}", TestContext.Current.CancellationToken);
            var delegationsToAgentPayload = await getDelegationsToAgent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var delegationToAgentResult = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(delegationsToAgentPayload);

            Assert.NotEmpty(delegationToAgentResult.Items);

            var agentAccess = delegationToAgentResult.Items.FirstOrDefault();
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, agentAccess.Client.Id);
            Assert.Equal(RoleConstants.Rightholder.Entity.Code, agentAccess.Access.FirstOrDefault()?.Role?.Code);
            Assert.Equal(PackageConstants.Customs.Entity.Urn, agentAccess.Access.FirstOrDefault()?.Packages?.FirstOrDefault().Urn);

            var getDelegationFromClient = await client.GetAsync($"{Route}/clients/accesspackages?party={TestEntities.OrganizationVerdiqAS.Id}&from={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);
            var delegationsFromClientPayload = await getDelegationFromClient.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var delegationsFromClientResult = JsonSerializer.Deserialize<PaginatedResult<AgentDto>>(delegationsFromClientPayload);

            Assert.NotEmpty(delegationsFromClientResult.Items);

            var accessToClient = delegationsFromClientResult.Items.FirstOrDefault();
            Assert.Equal(TestEntities.PersonPaula.Id, accessToClient.Agent.Id);
            Assert.Equal(RoleConstants.Rightholder.Entity.Code, accessToClient.Access.FirstOrDefault()?.Role?.Code);
            Assert.Equal(PackageConstants.Customs.Entity.Urn, accessToClient.Access.FirstOrDefault()?.Packages?.FirstOrDefault().Urn);

            static async Task<List<DelegationDto>> ShouldDelegateSuccessfully(HttpClient client)
            {
                var response = await client.PostAsJsonAsync(
                    $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}",
                    new DelegationBatchInputDto()
                    {
                        Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn]
                        }
                        ]
                    },
                    TestContext.Current.CancellationToken
                );

                var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);

                return JsonSerializer.Deserialize<List<DelegationDto>>(data);
            }
        }

        [Fact]
        public async Task DelegateAccessPackageToAgent_WithPackageClientHaventDelegatedToParty_Returns400WhenUserNotAuthorized()
        {
            var client = CreateClient();
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [
                                PackageConstants.Accident.Entity.Urn,
                                PackageConstants.CreditAndSettlementArrangements.Entity.Urn,
                            ]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);

            Assert.Equal(2, problem.Errors.Count);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.UserNotAuthorized.ErrorCode, error.ErrorCode);
            });
        }

        [Fact]
        public async Task DelegateAccessPackageToAgent_WithCanDelegateFalse_Returns400WhenPackageNotDelegable()
        {
            var client = CreateClient();
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [
                                PackageConstants.AccessManager.Entity.Urn,
                                PackageConstants.DelegableMaskinportenScopes.Entity.Urn,
                            ]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);

            Assert.Equal(2, problem.Errors.Count);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.PackageIsNotDelegable.ErrorCode, error.ErrorCode);
            });
        }

        [Fact]
        public async Task DelegateAccessPackageToAgent_WithUnknownFromAndTo_Returns400WithFromAndToQueryPointers()
        {
            var client = CreateClient();
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={Guid.NewGuid()}&to={Guid.NewGuid()}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);

            Assert.Equal(2, problem.Errors.Count);
            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/from"));
            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/to"));
        }
    }

    [IntegrationTest]
    public class DelegateAccessPackageToAgentWithCCRRole : IClassFixture<ApiFixture>
    {
        public DelegateAccessPackageToAgentWithCCRRole(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DelegateAccessPackageToAgentWithCCRRole>(db =>
            {
                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };
                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };
                var agentFromVerdiqToOrjan = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonOrjan,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Assignments.Add(agentFromVerdiqToOrjan);

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task DelegateAccessPackageToAgent_WithValidInput_Returns200WithDelegationResult()
        {
            var client = CreateClient();
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Packages = [
                                PackageConstants.AccountantWithSigningRights.Entity.Urn,
                                PackageConstants.AccountantWithoutSigningRights.Entity.Urn
                            ]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonOrjan}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                            {
                                Role = RoleConstants.Accountant.Entity.Code,
                                Packages = [
                                    PackageConstants.AccountantWithSigningRights.Entity.Urn,
                                ]
                            }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var getDelegationsToAgent = await client.GetAsync($"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.PersonOrjan}", TestContext.Current.CancellationToken);
            var delegationsToAgentPayload = await getDelegationsToAgent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var delegationToAgentResult = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(delegationsToAgentPayload);

            Assert.NotEmpty(delegationToAgentResult.Items);

            var orgs = delegationToAgentResult.Items.FirstOrDefault();
            Assert.Single(orgs.Access);
            Assert.Single(orgs.Access.FirstOrDefault()?.Packages);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, orgs.Client.Id);
            Assert.Equal(RoleConstants.Accountant.Entity.Code, orgs.Access.FirstOrDefault()?.Role?.Code);
            Assert.Equal(PackageConstants.AccountantWithSigningRights.Entity.Urn, orgs.Access.FirstOrDefault()?.Packages?.FirstOrDefault().Urn);

            var getDelegationFromClient = await client.GetAsync($"{Route}/clients/accesspackages?party={TestEntities.OrganizationVerdiqAS.Id}&from={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);
            var delegationsFromClientPayload = await getDelegationFromClient.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var delegationsFromClientResult = JsonSerializer.Deserialize<PaginatedResult<AgentDto>>(delegationsFromClientPayload);

            Assert.NotEmpty(delegationsFromClientResult.Items);

            var paulasAccess = delegationsFromClientResult.Items.FirstOrDefault(p => p.Agent.Id == TestEntities.PersonPaula);
            var orjanAccess = delegationsFromClientResult.Items.FirstOrDefault(p => p.Agent.Id == TestEntities.PersonOrjan);
            Assert.NotNull(paulasAccess);
            Assert.NotNull(orjanAccess);

            Assert.Single(paulasAccess.Access);
            Assert.Equal(2, paulasAccess.Access.FirstOrDefault()?.Packages.Length);

            Assert.Single(orjanAccess.Access);
            Assert.Single(orjanAccess.Access.FirstOrDefault()?.Packages);
        }

        [Fact]
        public async Task DelegateAccessPackageToAgent_WithPackageClientHaventDelegatedToParty_Returns400WhenUserNotAuthorized()
        {
            var client = CreateClient();
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Packages = [
                                PackageConstants.Accident.Entity.Urn,
                                PackageConstants.CreditAndSettlementArrangements.Entity.Urn,
                            ]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);

            Assert.Equal(2, problem.Errors.Count);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.UserNotAuthorized.ErrorCode, error.ErrorCode);
            });
        }

        [Fact]
        public async Task DelegateAccessPackageToAgent_WithCanDelegateFalse_Returns400WhenPackageNotDelegable()
        {
            var client = CreateClient();
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Packages = [
                                PackageConstants.AccessManager.Entity.Urn,
                                PackageConstants.DelegableMaskinportenScopes.Entity.Urn,
                            ]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);

            Assert.Equal(2, problem.Errors.Count);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.PackageIsNotDelegable.ErrorCode, error.ErrorCode);
            });
        }
    }

    /// <summary>
    /// <see cref="ClientDelegationController.DelegateAccessPackageToAgent(Guid, Guid, Guid, DelegationBatchInputDto, CancellationToken)"/>
    /// Tests that delegating to a system user without an existing Agent Assignment creates the assignment automatically.
    /// </summary>
    [IntegrationTest]
    public class DelegateAccessPackageToSystemUserWithoutAgentAssignment : IClassFixture<ApiFixture>
    {
        public DelegateAccessPackageToSystemUserWithoutAgentAssignment(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DelegateAccessPackageToSystemUserWithoutAgentAssignment>(db =>
            {
                var rightholderfromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs.Id,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.OrganizationVerdiqAS.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task DelegateAccessPackageToSystemUser_WithoutExistingAgentAssignment_CreatesAssignmentAndSucceeds()
        {
            var client = CreateClient();

            // Verify no agent assignment exists before delegation
            await Fixture.QueryDb(async db =>
            {
                var existingAssignment = await db.Assignments
                    .Where(a => a.FromId == TestEntities.OrganizationVerdiqAS.Id
                        && a.ToId == TestEntities.SystemUserClient.Id
                        && a.RoleId == RoleConstants.Agent.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.Null(existingAssignment);
            });

            // Delegate to system user without existing agent assignment
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.SystemUserClient}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var delegationResult = JsonSerializer.Deserialize<List<DelegationDto>>(data);
            Assert.NotEmpty(delegationResult);
            Assert.True(delegationResult.All(d => d.Changed));
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, delegationResult.First().FromId);
            Assert.Equal(TestEntities.SystemUserClient.Id, delegationResult.First().ToId);
            Assert.Equal(TestEntities.OrganizationVerdiqAS.Id, delegationResult.First().ViaId);

            // Verify agent assignment was automatically created
            await Fixture.QueryDb(async db =>
            {
                var createdAssignment = await db.Assignments
                    .Where(a => a.FromId == TestEntities.OrganizationVerdiqAS.Id
                        && a.ToId == TestEntities.SystemUserClient.Id
                        && a.RoleId == RoleConstants.Agent.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.NotNull(createdAssignment);
            });

            // Verify delegation was created
            await Fixture.QueryDb(async db =>
            {
                var delegation = await db.Delegations
                    .Include(d => d.DelegationPackages)
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id
                        && d.To.ToId == TestEntities.SystemUserClient.Id
                        && d.From.FromId == TestEntities.OrganizationNordisAS.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.NotNull(delegation);
                Assert.NotEmpty(delegation.DelegationPackages);
                Assert.Contains(delegation.DelegationPackages, dp => dp.PackageId == PackageConstants.Customs.Id);
            });
        }
    }

    #endregion

    #region DELETE accessmanagement/api/v1/enduser/clientdelegations/agents/accesspackages

    /// <summary>
    /// <see cref="ClientDelegationController.DeleteAgentAccessPackage(Guid, Guid, Guid, DelegationBatchInputDto, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DeleteAgentAccessPackageAndDelegation : IClassFixture<ApiFixture>
    {
        public DeleteAgentAccessPackageAndDelegation(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteAgentAccessPackageAndDelegation>(db =>
            {
                var rightholderfromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };
                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs.Id,
                });

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Aquaculture.Id,
                });

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.TechnicalInteractionWithTheNorwegianTaxAgency.Id,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task DelegateAccessPackageToAgent_DeleteAgentAccessPackageAndDelegation_Returns200WithDeleteResults()
        {
            // Create Delegation
            var client = CreateClient();
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [
                                PackageConstants.Customs.Entity.Urn,
                                PackageConstants.Aquaculture.Entity.Urn,
                                PackageConstants.TechnicalInteractionWithTheNorwegianTaxAgency.Entity.Urn,
                            ]
                        },
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Packages = [
                                PackageConstants.AccountantWithSigningRights.Entity.Urn
                            ]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            // 1. Verify that two delegations exists in DB
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .GroupJoin(
                        db.DelegationPackages,
                        d => d.Id,
                        dp => dp.DelegationId,
                        (d, dp) =>
                        new
                        {
                            d.From.Role,
                            Delegation = d,
                            DelegationPackages = dp,
                        })
                    .ToListAsync(TestContext.Current.CancellationToken);

                Assert.NotNull(delegation);

                // 1. Should be three package delegation for rightholder and one for accountant.
                Assert.Equal(3, delegation.FirstOrDefault(d => d.Role.Id == RoleConstants.Rightholder).DelegationPackages.Count());
                Assert.Single(delegation.FirstOrDefault(d => d.Role.Id == RoleConstants.Accountant).DelegationPackages);
            });

            // 2. Delete one package under rightholder role
            var deleteResult = await ShouldDeleteSuccessfully(client, RoleConstants.Rightholder.Entity.Code, PackageConstants.TechnicalInteractionWithTheNorwegianTaxAgency.Entity.Urn);
            Assert.NotEmpty(deleteResult);
            Assert.True(deleteResult.All(d => d.Changed));
            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .GroupJoin(
                        db.DelegationPackages,
                        d => d.Id,
                        dp => dp.DelegationId,
                        (d, dp) =>
                        new
                        {
                            d.From.Role,
                            Delegation = d,
                            DelegationPackages = dp,
                        })
                    .ToListAsync(TestContext.Current.CancellationToken);

                Assert.NotNull(delegation);

                // 2. two delegation should still be present.
                Assert.Equal(2, delegation.FirstOrDefault(d => d.Role.Id == RoleConstants.Rightholder).DelegationPackages.Count());
                Assert.Single(delegation.FirstOrDefault(d => d.Role.Id == RoleConstants.Accountant).DelegationPackages);
            });

            // 3. Delete another package under rightholder role.
            deleteResult = await ShouldDeleteSuccessfully(client, RoleConstants.Rightholder.Entity.Code, PackageConstants.Customs.Entity.Urn, PackageConstants.TechnicalInteractionWithTheNorwegianTaxAgency.Entity.Urn);
            Assert.NotEmpty(deleteResult);
            Assert.Single(deleteResult, d => d.Changed);
            Assert.Single(deleteResult, d => !d.Changed);
            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .GroupJoin(
                        db.DelegationPackages,
                        d => d.Id,
                        dp => dp.DelegationId,
                        (d, dp) =>
                        new
                        {
                            d.From.Role,
                            Delegation = d,
                            DelegationPackages = dp,
                        })
                    .ToListAsync(TestContext.Current.CancellationToken);

                // 3. one package delegation should still be present for each role.
                Assert.NotNull(delegation);

                Assert.Single(delegation.FirstOrDefault(d => d.Role.Id == RoleConstants.Rightholder).DelegationPackages);
                Assert.Single(delegation.FirstOrDefault(d => d.Role.Id == RoleConstants.Accountant).DelegationPackages);
            });

            // 5. delete all except packages except for accountant package. Delegation for rightholder should be gone.
            deleteResult = await ShouldDeleteSuccessfully(client, RoleConstants.Rightholder.Entity.Code, PackageConstants.Aquaculture.Entity.Urn);
            Assert.NotEmpty(deleteResult);
            Assert.Single(deleteResult, d => d.Changed);
            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .GroupJoin(
                        db.DelegationPackages,
                        d => d.Id,
                        dp => dp.DelegationId,
                        (d, dp) =>
                        new
                        {
                            d.From.Role,
                            Delegation = d,
                            DelegationPackages = dp,
                        })
                    .ToListAsync(TestContext.Current.CancellationToken);

                // 5. all package delegations should be gone for rightholder thus it delegations should be gone as well.
                Assert.NotNull(delegation);

                Assert.Null(delegation.FirstOrDefault(d => d.Role.Id == RoleConstants.Rightholder));
                Assert.Single(delegation.FirstOrDefault(d => d.Role.Id == RoleConstants.Accountant).DelegationPackages);
            });

            // 6. Delete final package for accountant role.
            deleteResult = await ShouldDeleteSuccessfully(client, RoleConstants.Accountant.Entity.Code, PackageConstants.AccountantWithSigningRights.Entity.Urn);
            Assert.NotEmpty(deleteResult);
            Assert.Single(deleteResult, d => d.Changed);
            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .GroupJoin(
                        db.DelegationPackages,
                        d => d.Id,
                        dp => dp.DelegationId,
                        (d, dp) =>
                        new
                        {
                            d.From.Role,
                            Delegation = d,
                            DelegationPackages = dp,
                        })
                    .ToListAsync(TestContext.Current.CancellationToken);

                // 6. There should be no package delegations left, thus both delegations should be null.
                Assert.NotNull(delegation);

                Assert.Null(delegation.FirstOrDefault(d => d.Role.Id == RoleConstants.Rightholder));
                Assert.Null(delegation.FirstOrDefault(d => d.Role.Id == RoleConstants.Accountant));
            });

            static async Task<List<DelegationDto>> ShouldDeleteSuccessfully(HttpClient client, string role, params string[] packages)
            {
                // Delete Delegation
                using var request = new HttpRequestMessage(HttpMethod.Delete, $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}")
                {
                    Content = JsonContent.Create(new DelegationBatchInputDto()
                    {
                        Values = [
                            new()
                        {
                            Role = role,
                            Packages = [.. packages],
                        }
                        ]
                    })
                };

                var deleteResponse = await client.SendAsync(request, TestContext.Current.CancellationToken);
                var deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

                Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
                var deleteResult = JsonSerializer.Deserialize<List<DelegationDto>>(deleteResponsePayload);
                return deleteResult;
            }
        }
    }

    /// <summary>
    /// <see cref="ClientDelegationController.DeleteAgentAccessPackage(Guid, Guid, Guid, DelegationBatchInputDto, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DeleteAgentAccessPackageWithDelegationResources : IClassFixture<ApiFixture>
    {
        public DeleteAgentAccessPackageWithDelegationResources(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteAgentAccessPackageWithDelegationResources>(db =>
            {
                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };

                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                var delegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var rolePackage = db.RolePackages.FirstOrDefault(r => r.RoleId == RoleConstants.Accountant && r.PackageId == PackageConstants.AccountantWithSigningRights);
                var delegationPackageToPaula = new DelegationPackage()
                {
                    DelegationId = delegationToPaula.Id,
                    RolePackageId = rolePackage.Id,
                    PackageId = PackageConstants.AccountantWithSigningRights,
                };

                var assignmentResourceAccountant = new AssignmentResource()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                var delegationResourceToPaula = new DelegationResource()
                {
                    DelegationId = delegationToPaula.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    AssignmentResourceId = assignmentResourceAccountant.Id,
                };

                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Delegations.Add(delegationToPaula);
                db.DelegationPackages.Add(delegationPackageToPaula);
                db.AssignmentResources.Add(assignmentResourceAccountant);
                db.DelegationResources.Add(delegationResourceToPaula);

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task DeleteLastAccessPackage_WithRemainingDelegationResources_Returns200AndKeepsDelegation()
        {
            var client = CreateClient();

            // Delete the only package on the delegation
            using var request = new HttpRequestMessage(HttpMethod.Delete, $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}")
            {
                Content = JsonContent.Create(new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Packages = [PackageConstants.AccountantWithSigningRights.Entity.Urn],
                        }
                    ]
                })
            };

            var deleteResponse = await client.SendAsync(request, TestContext.Current.CancellationToken);
            var deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
            var deleteResult = JsonSerializer.Deserialize<List<DelegationDto>>(deleteResponsePayload);
            Assert.Single(deleteResult, d => d.Changed);

            // The delegation must survive because it still has delegated resources
            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .Include(d => d.DelegationPackages)
                    .Include(d => d.DelegationResources)
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id
                        && d.To.ToId == TestEntities.PersonPaula.Id
                        && d.From.FromId == TestEntities.OrganizationNordisAS.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.NotNull(delegation);
                Assert.Empty(delegation.DelegationPackages);
                Assert.NotEmpty(delegation.DelegationResources);
            });
        }
    }

    /// <summary>
    /// <see cref="ClientDelegationController.DeleteAgentAccessPackage(Guid, Guid, Guid, DelegationBatchInputDto, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DeleteAgentAccessPackage : IClassFixture<ApiFixture>
    {
        public DeleteAgentAccessPackage(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteAgentAccessPackage>(db =>
            {
                var rightholderfromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };
                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };
                var agentFromVerdiqToOrjan = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonOrjan,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Assignments.Add(agentFromVerdiqToOrjan);

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs.Id,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ} {AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_WRITE}"));
            });

            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task DeleteAccessPackageToAgent_WithValidInput_Returns200WithDeleteResult()
        {
            // Create Delegation
            var client = CreateClient();
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            response = await client.PostAsJsonAsync(
            $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonOrjan}",
            new DelegationBatchInputDto()
            {
                Values = [
                    new()
                    {
                        Role = RoleConstants.Rightholder.Entity.Code,
                        Packages = [PackageConstants.Customs.Entity.Urn]
                    }
                ]
            },
            TestContext.Current.CancellationToken
            );

            await Fixture.QueryDb(db =>
            {
                Assert.Equal(2, db.Delegations.Count());
                return Task.CompletedTask;
            });

            data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            // Verify Delegation exists
            var getDelegationsToAgent = await client.GetAsync($"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.PersonPaula}", TestContext.Current.CancellationToken);
            var delegationsToAgentPayload = await getDelegationsToAgent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var delegationToAgentResult = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(delegationsToAgentPayload);

            Assert.NotEmpty(delegationToAgentResult.Items.FirstOrDefault()?.Access.FirstOrDefault()?.Packages);

            var deleteResult = await ShouldDeleteSuccessfully(client);
            await Fixture.QueryDb(async db =>
            {
                Assert.True(await db.Delegations.Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS && d.To.ToId == TestEntities.PersonOrjan).AnyAsync(TestContext.Current.CancellationToken));
                Assert.False(await db.Delegations.Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS && d.To.ToId == TestEntities.PersonPaula).AnyAsync(TestContext.Current.CancellationToken));
            });

            // Assert that changes were actually applied.
            Assert.NotEmpty(deleteResult);
            Assert.True(deleteResult.All(d => d.Changed));

            deleteResult = await ShouldDeleteSuccessfully(client);

            // Assert that no changes were applied.
            Assert.NotEmpty(deleteResult);
            Assert.False(deleteResult.All(d => d.Changed));

            // Verify Delegation deleted
            getDelegationsToAgent = await client.GetAsync($"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&to={TestEntities.PersonPaula}", TestContext.Current.CancellationToken);
            delegationsToAgentPayload = await getDelegationsToAgent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            delegationToAgentResult = JsonSerializer.Deserialize<PaginatedResult<Authorization.Api.Contracts.AccessManagement.ClientDto>>(delegationsToAgentPayload);

            Assert.Empty(delegationToAgentResult.Items);

            static async Task<List<DelegationDto>> ShouldDeleteSuccessfully(HttpClient client)
            {
                // Delete Delegation
                using var request = new HttpRequestMessage(HttpMethod.Delete, $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&from={TestEntities.OrganizationNordisAS}&to={TestEntities.PersonPaula}")
                {
                    Content = JsonContent.Create(new DelegationBatchInputDto()
                    {
                        Values = [
                            new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn]
                        }
                        ]
                    })
                };

                var deleteResponse = await client.SendAsync(request, TestContext.Current.CancellationToken);
                var deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

                Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
                var deleteResult = JsonSerializer.Deserialize<List<DelegationDto>>(deleteResponsePayload);
                return deleteResult;
            }
        }

        [Fact]
        public async Task DeleteAccessPackageToAgent_WithUnknownPartyFromAndTo_Returns400WithV1QueryPointers()
        {
            var client = CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Delete, $"{Route}/agents/accesspackages?party={Guid.NewGuid()}&from={Guid.NewGuid()}&to={Guid.NewGuid()}")
            {
                Content = JsonContent.Create(new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn]
                        }
                    ]
                })
            };

            var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);

            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/party"));
            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/from"));
            Assert.Contains(problem.Errors, e => e.Paths.Contains("$QUERY/to"));
            Assert.DoesNotContain(problem.Errors, e => e.Paths.Contains("$QUERY/client") || e.Paths.Contains("$QUERY/agent"));
        }
    }
    #endregion

    #region DELETE accessmanagement/api/v1/enduser/clientdelegations/my/clients/accesspackages

    /// <summary>
    /// <see cref="ClientDelegationController.DeleteMyPackagesToClientViaProvider(Guid, Guid, DelegationBatchInputDto, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DeleteMyClientAccessPackages : IClassFixture<ApiFixture>
    {
        public DeleteMyClientAccessPackages(ApiFixture fixture)
        {
            Fixture = fixture;
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, TestEntities.PersonPaula.Id.ToString()));
                claims.Add(new Claim("scope", AuthzConstants.SCOPE_PORTAL_ENDUSER));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task DeleteMyClientAccessPackages_WithUnknownProviderAndFrom_Returns400WithV1QueryPointers()
        {
            var client = CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Delete, $"{Route}/my/clients/accesspackages?provider={Guid.NewGuid()}&from={Guid.NewGuid()}")
            {
                Content = JsonContent.Create(new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn]
                        }
                    ]
                })
            };

            var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data);

            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/party"));
            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/from"));
            Assert.Contains(problem.Errors, e => e.Paths.Contains("$QUERY/to"));
            Assert.DoesNotContain(problem.Errors, e => e.Paths.Contains("$QUERY/provider") || e.Paths.Contains("$QUERY/client"));
        }
    }
    #endregion
}

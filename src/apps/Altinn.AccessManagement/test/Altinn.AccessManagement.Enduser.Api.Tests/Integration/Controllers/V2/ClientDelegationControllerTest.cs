using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Altinn.AccessManagement.Api.Enduser.Controllers.V2;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessManagement.Core.Models;
using Altinn.AccessManagement.TestUtils;
using Altinn.AccessManagement.TestUtils.Concurrency;
using Altinn.AccessManagement.TestUtils.Data;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessMgmt.Core.Services;
using Altinn.AccessMgmt.PersistenceEF.Audit;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.ABAC.Xacml.JsonProfile;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Altinn.Authorization.ProblemDetails;
using Altinn.Common.PEP.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ContractsV2 = Altinn.Authorization.Api.Contracts.AccessManagement.V2;

namespace Altinn.AccessManagement.Enduser.Api.Tests.Integration.Controllers.V2;

public class ClientDelegationControllerTest
{
    public const string Route = "accessmanagement/api/v2/enduser/clientdelegations";

    public static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    private const string DelegationUniqueIndex = "ix_delegation_fromid_toid_facilitatorid";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static readonly AuditValues TestAudit = new(SystemEntityConstants.StaticDataIngest, SystemEntityConstants.StaticDataIngest);

    #region GET accessmanagement/api/v2/enduser/clientdelegations/my/clients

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
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.MyClientDto>>(data);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Single(result.Items);
            Assert.NotEmpty(result.Items.FirstOrDefault().Clients);

            response = await client.GetAsync($"{Route}/my/clients?provider={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.MyClientDto>>(data);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Single(result.Items);
            Assert.Empty(result.Items.FirstOrDefault().Clients);
        }

        [Fact]
        public async Task ListMyClients_WithProviderFilter_Returns200IncludingDelegationResources()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/my/clients?provider={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.MyClientDto>>(data);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Single(result.Items);

            var verdiq = result.Items.FirstOrDefault(p => p?.Provider?.Id == TestEntities.OrganizationVerdiqAS);
            Assert.NotNull(verdiq);

            var verdiqClient = verdiq.Clients.FirstOrDefault();
            Assert.NotNull(verdiqClient);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, verdiqClient.Client.Id);

            var access = verdiqClient.Access.FirstOrDefault(a => a.Role.Id == RoleConstants.Accountant);
            Assert.NotNull(access);

            var accessResource = Assert.Single(access.Resources);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, accessResource.Id);
            Assert.Equal(TestData.MattilsynetBakeryService.RefId, accessResource.RefId);
        }

        [Fact]
        public async Task ListMyClients_WithProviderFilterForProviderWithoutDelegationResources_Returns200WithEmptyResources()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/my/clients?provider={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.MyClientDto>>(data);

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
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.MyClientDto>>(data);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            Assert.Equal(2, result.Items.Count());
            var verdiq = result.Items.FirstOrDefault(p => p?.Provider?.Id == TestEntities.OrganizationVerdiqAS);
            var nordis = result.Items.FirstOrDefault(p => p?.Provider?.Id == TestEntities.OrganizationNordisAS);
            Assert.Empty(nordis.Clients);

            Assert.Single(verdiq.Clients);
            var verdiqClients = verdiq.Clients.FirstOrDefault();

            Assert.Single(verdiqClients.Access);
            var verdiqAccess = verdiqClients.Access.FirstOrDefault();

            Assert.Equal(2, verdiqAccess.Packages.Count);
            var verdiqPackageAccountantWithSigningRights = verdiqAccess.Packages.FirstOrDefault(p => p.Id == PackageConstants.AccountantWithSigningRights);
            var verdiqPackageAccountantSalary = verdiqAccess.Packages.FirstOrDefault(p => p.Id == PackageConstants.AccountantSalary);

            Assert.NotNull(verdiqPackageAccountantWithSigningRights);
            Assert.NotNull(verdiqPackageAccountantSalary);

            Assert.Equal(RoleConstants.Accountant.Id, verdiqAccess.Role.Id);
            Assert.Equal(PackageConstants.AccountantWithSigningRights, verdiqPackageAccountantWithSigningRights.Id);
            Assert.Equal(PackageConstants.AccountantSalary, verdiqPackageAccountantSalary.Id);

            Assert.Equal(TestEntities.OrganizationVerdiqAS.Id, verdiq.Provider.Id);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, verdiqClients.Client.Id);

            Assert.Single(verdiqAccess.Resources);
            var verdiqResource = verdiqAccess.Resources.FirstOrDefault();
            Assert.NotNull(verdiqResource);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, verdiqResource.Id);
            Assert.Equal(TestData.MattilsynetBakeryService.RefId, verdiqResource.RefId);
        }
    }
    #endregion

    #region GET accessmanagement/api/v2/enduser/clientdelegations/my/clientproviders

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
        public async Task ListMyClientProviders_ForPersonWithAgentAssignments_Returns200WithProviders()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/my/clientproviders", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.MyClientProviderDto>>(data);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(2, result.Items.Count());

            var verdiq = result.Items.FirstOrDefault(p => p.Provider.Id == TestEntities.OrganizationVerdiqAS);
            Assert.NotNull(verdiq);
            Assert.NotNull(verdiq.Provider);
            Assert.NotEqual(default, verdiq.ProviderAddedAt);
        }
    }
    #endregion

    #region DELETE accessmanagement/api/v2/enduser/clientdelegations/my/clientproviders

    /// <summary>
    /// <see cref="ClientDelegationController.DeleteMyAgentViaParty(Guid, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DeleteMyClientProvider : IClassFixture<ApiFixture>
    {
        public DeleteMyClientProvider(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteMyClientProvider>(db =>
            {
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
        public async Task DeleteMyClientProvider_ForProviderWithoutDelegations_Returns204AndRemovesAgentAssignment()
        {
            var client = CreateClient();

            var response = await client.DeleteAsync($"{Route}/my/clientproviders?provider={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

            await Fixture.QueryDb(static async db =>
            {
                var assignment = await db.Assignments
                    .Where(a => a.FromId == TestEntities.OrganizationNordisAS.Id && a.ToId == TestEntities.PersonPaula.Id && a.RoleId == RoleConstants.Agent.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.Null(assignment);
            });
        }
    }
    #endregion

    #region GET accessmanagement/api/v2/enduser/clientdelegations/clients

    /// <summary>
    /// <see cref="ClientDelegationController.GetClients(Guid, List{string}?, List{string}?, List{string}?, AccessManagement.Api.Enduser.Models.PagingInput, Altinn.Authorization.Api.Contracts.AccessManagement.Enums.FilterMatch, CancellationToken)"/>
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

                var agentFromPaulaToNordis = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                // A second client without assignment resources, used to assert the resources filter.
                var rightholderFromOkernToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationOkernBorettslag.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                // Business manager clients used to assert the packages filter against the
                // variant scoped forretningsforer-eiendom role package: the BRL client holds
                // it, the BEDR main unit does not.
                var businessManagerFromOkernToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationOkernBorettslag.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.BusinessManager,
                };

                var businessManagerFromMainUnitNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.MainUnitNordis.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.BusinessManager,
                };

                var assignmentResourceForAccountant = new AssignmentResource()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromPaulaToNordis);
                db.Assignments.Add(rightholderFromOkernToVerdiq);
                db.Assignments.Add(businessManagerFromOkernToVerdiq);
                db.Assignments.Add(businessManagerFromMainUnitNordisToVerdiq);

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderfromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs,
                });

                // The accountant assignment holds both a package and a resource, so a filtered
                // client lists full access for the matching assignment.
                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs,
                });

                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = rightholderFromOkernToVerdiq.Id,
                    PackageId = PackageConstants.Customs,
                });

                db.AssignmentResources.Add(assignmentResourceForAccountant);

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
        public async Task ListClient_ForOrganizationWithRightholderAssignment_Returns200WithRightholderClientAndCustomsPackage()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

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
        public async Task ListClient_ForOrganizationWithAccountantAssignmentResource_Returns200WithResourceInAccess()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            var nordisClient = result.Items.FirstOrDefault(p => p.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.NotNull(nordisClient);

            var accountantAccess = nordisClient.Access.FirstOrDefault(a => a.Role.Id == RoleConstants.Accountant);
            Assert.NotNull(accountantAccess);

            var accountantResource = Assert.Single(accountantAccess.Resources);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, accountantResource.Id);
            Assert.Equal(TestData.MattilsynetBakeryService.RefId, accountantResource.RefId);
        }

        [Fact]
        public async Task ListClient_ForOrganizationWithRightholderAssignment_Returns200WithEmptyResourcesOnRightholder()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&roles=rettighetshaver", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            var nordisClient = result.Items.FirstOrDefault(p => p.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.NotNull(nordisClient);

            var rightholderAccess = nordisClient.Access.FirstOrDefault(a => a.Role.Id == RoleConstants.Rightholder);
            Assert.NotNull(rightholderAccess);

            Assert.Empty(rightholderAccess.Resources);
        }

        [Fact]
        public async Task ListClient_ForOrganizationWithAccountantRoleFilter_Returns200WithResourceInFilteredAccess()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&roles=regnskapsforer", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            var nordisClient = result.Items.FirstOrDefault(p => p.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.NotNull(nordisClient);

            Assert.DoesNotContain(nordisClient.Access, a => a.Role.Id == RoleConstants.Rightholder);

            var accountantAccess = nordisClient.Access.FirstOrDefault(a => a.Role.Id == RoleConstants.Accountant);
            Assert.NotNull(accountantAccess);

            var accountantResource = Assert.Single(accountantAccess.Resources);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, accountantResource.Id);
            Assert.Equal(TestData.MattilsynetBakeryService.RefId, accountantResource.RefId);
        }

        [Fact]
        public async Task ListClient_WithResourcesFilter_Returns200WithOnlyClientHoldingAssignmentResource()
        {
            var client = CreateClient();

            // Both clients are listed without the filter.
            var unfilteredResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, unfilteredResponse.StatusCode);
            var unfilteredData = await unfilteredResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var unfilteredResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(unfilteredData);

            Assert.Contains(unfilteredResult.Items, p => p.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.Contains(unfilteredResult.Items, p => p.Client.Id == TestEntities.OrganizationOkernBorettslag.Id);

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&resources={TestData.MattilsynetBakeryService.RefId}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            var nordisClient = Assert.Single(result.Items);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);

            // The whole client relationship is listed: the filter selects the client and trims the
            // resource lists, while packages and the other role entries stay intact.
            var accountantAccess = nordisClient.Access.FirstOrDefault(a => a.Role.Id == RoleConstants.Accountant);
            Assert.NotNull(accountantAccess);

            var resource = Assert.Single(accountantAccess.Resources);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, resource.Id);
            Assert.Equal(TestData.MattilsynetBakeryService.RefId, resource.RefId);

            Assert.Contains(accountantAccess.Packages, p => p.Id == PackageConstants.Customs.Id);

            var rightholderAccess = nordisClient.Access.FirstOrDefault(a => a.Role.Id == RoleConstants.Rightholder);
            Assert.NotNull(rightholderAccess);
            Assert.Empty(rightholderAccess.Resources);
        }

        [Fact]
        public async Task ListClient_WithUnknownResourcesFilter_Returns200WithEmptyResult()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&resources=unknown-resource-ref", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            Assert.Empty(result.Items);
        }

        [Fact]
        public async Task ListClient_WithResourcesAndRolesFilter_Returns200WithClientsMatchingBothFilters()
        {
            var client = CreateClient();

            // The accountant assignment holds the resource, so the combined filter matches.
            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&roles=regnskapsforer&resources={TestData.MattilsynetBakeryService.RefId}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            var nordisClient = Assert.Single(result.Items);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);

            var accountantAccess = Assert.Single(nordisClient.Access);
            Assert.Equal(RoleConstants.Accountant.Id, accountantAccess.Role.Id);

            var resource = Assert.Single(accountantAccess.Resources);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, resource.Id);
            Assert.Equal(TestData.MattilsynetBakeryService.RefId, resource.RefId);

            // No rightholder assignment holds the resource, so the combined filter matches nothing.
            response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&roles=rettighetshaver&resources={TestData.MattilsynetBakeryService.RefId}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            Assert.Empty(result.Items);
        }

        [Fact]
        public async Task ListClient_WithPackagesFilter_Returns200WithOnlyClientHoldingPackage()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&packages={PackageConstants.AccountantSalary.Entity.Urn}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            // Only the client holding the package through its accountant role is selected. The
            // package list is trimmed to the match while the resource list stays intact.
            var nordisClient = Assert.Single(result.Items);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);

            var accountantAccess = Assert.Single(nordisClient.Access);
            Assert.Equal(RoleConstants.Accountant.Id, accountantAccess.Role.Id);

            var package = Assert.Single(accountantAccess.Packages);
            Assert.Equal(PackageConstants.AccountantSalary.Id, package.Id);

            var resource = Assert.Single(accountantAccess.Resources);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, resource.Id);
            Assert.Equal(TestData.MattilsynetBakeryService.RefId, resource.RefId);
        }

        [Fact]
        public async Task ListClient_WithPackagesFilterOnVariantScopedRolePackage_Returns200WithoutVariantMismatchedClient()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&packages={PackageConstants.BusinessManagerRealEstate.Entity.Urn}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            // The BEDR client's only relation to the package is a role package scoped to the
            // ESEK and BRL variants, so the filter must not select it.
            Assert.DoesNotContain(result.Items, c => c.Client.Id == TestEntities.MainUnitNordis.Id);

            // The BRL client holds the package through the variant scoped role package and is
            // returned carrying it.
            var brlClient = Assert.Single(result.Items);
            Assert.Equal(TestEntities.OrganizationOkernBorettslag.Id, brlClient.Client.Id);

            var businessManagerAccess = Assert.Single(brlClient.Access);
            Assert.Equal(RoleConstants.BusinessManager.Id, businessManagerAccess.Role.Id);

            var package = Assert.Single(businessManagerAccess.Packages);
            Assert.Equal(PackageConstants.BusinessManagerRealEstate.Id, package.Id);
        }

        [Fact]
        public async Task ListClient_WithMultiplePackagesFilter_Returns200WithClientsHoldingAnyFilterPackage()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&packages={PackageConstants.AccountantSalary.Entity.Urn}&packages={PackageConstants.BusinessManagerRealEstate.Entity.Urn}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            // Each client holds exactly one of the filter packages, so both are returned and
            // each renders only the package it holds.
            Assert.Equal(2, result.Items.Count());

            var nordisClient = result.Items.FirstOrDefault(c => c.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.NotNull(nordisClient);
            var accountantAccess = Assert.Single(nordisClient.Access);
            Assert.Equal(RoleConstants.Accountant.Id, accountantAccess.Role.Id);
            var accountantPackage = Assert.Single(accountantAccess.Packages);
            Assert.Equal(PackageConstants.AccountantSalary.Id, accountantPackage.Id);

            var brlClient = result.Items.FirstOrDefault(c => c.Client.Id == TestEntities.OrganizationOkernBorettslag.Id);
            Assert.NotNull(brlClient);
            var businessManagerAccess = Assert.Single(brlClient.Access);
            Assert.Equal(RoleConstants.BusinessManager.Id, businessManagerAccess.Role.Id);
            var businessManagerPackage = Assert.Single(businessManagerAccess.Packages);
            Assert.Equal(PackageConstants.BusinessManagerRealEstate.Id, businessManagerPackage.Id);
        }

        [Fact]
        public async Task ListClient_WithMultiplePackagesFilterAndFilterMatchAll_Returns200WithOnlyClientHoldingEveryFilterPackage()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&packages={PackageConstants.AccountantSalary.Entity.Urn}&packages={PackageConstants.Customs.Entity.Urn}&match=all", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            // The accountant client covers the filter through both ways in: the salary package
            // comes from the accountant role, the customs package from a direct delegation. The
            // BRL client only holds the customs package and is left out.
            var nordisClient = Assert.Single(result.Items);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);

            var accountantAccess = nordisClient.Access.FirstOrDefault(a => a.Role.Id == RoleConstants.Accountant);
            Assert.NotNull(accountantAccess);
            Assert.Contains(accountantAccess.Packages, p => p.Id == PackageConstants.AccountantSalary.Id);
            Assert.Contains(accountantAccess.Packages, p => p.Id == PackageConstants.Customs.Id);
        }

        [Fact]
        public async Task ListClient_WithMultiplePackagesFilterAndFilterMatchAny_Returns200WithSameClientsAsWithoutMatch()
        {
            var client = CreateClient();

            var packagesFilter = $"packages={PackageConstants.AccountantSalary.Entity.Urn}&packages={PackageConstants.Customs.Entity.Urn}";

            var anyResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&{packagesFilter}&match=any", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, anyResponse.StatusCode);
            var anyData = await anyResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var anyResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(anyData);

            Assert.Contains(anyResult.Items, c => c.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.Contains(anyResult.Items, c => c.Client.Id == TestEntities.OrganizationOkernBorettslag.Id);

            var defaultResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&{packagesFilter}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, defaultResponse.StatusCode);
            var defaultData = await defaultResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var defaultResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(defaultData);

            Assert.Equal(
                defaultResult.Items.Select(c => c.Client.Id).Order(),
                anyResult.Items.Select(c => c.Client.Id).Order());
        }

        [Fact]
        public async Task ListClient_WithSinglePackageFilterAndFilterMatchAll_Returns200WithSameClientsAsAnyMode()
        {
            var client = CreateClient();

            var allResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&packages={PackageConstants.Customs.Entity.Urn}&match=all", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, allResponse.StatusCode);
            var allData = await allResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var allResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(allData);

            Assert.Contains(allResult.Items, c => c.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.Contains(allResult.Items, c => c.Client.Id == TestEntities.OrganizationOkernBorettslag.Id);

            var anyResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&packages={PackageConstants.Customs.Entity.Urn}&match=any", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, anyResponse.StatusCode);
            var anyData = await anyResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var anyResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(anyData);

            Assert.Equal(
                anyResult.Items.Select(c => c.Client.Id).Order(),
                allResult.Items.Select(c => c.Client.Id).Order());
        }

        [Fact]
        public async Task ListClient_WithMultipleRolesFilterAndFilterMatchAll_Returns200WithOnlyClientHoldingEveryFilterRole()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&roles=regnskapsforer&roles=rettighetshaver&match=all", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);

            // Nordis carries both an accountant and a rightholder assignment, so it covers the
            // filter. The BRL client only has the business manager role and is left out.
            var nordisClient = Assert.Single(result.Items);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);
            Assert.Contains(nordisClient.Access, a => a.Role.Id == RoleConstants.Accountant);
            Assert.Contains(nordisClient.Access, a => a.Role.Id == RoleConstants.Rightholder);
        }

        [Fact]
        public async Task ListClient_WithRolesNoClientHoldsTogetherAndFilterMatchAll_Returns200WithEmptyResult()
        {
            var client = CreateClient();

            var rolesFilter = "roles=regnskapsforer&roles=forretningsforer";

            var allResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&{rolesFilter}&match=all", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, allResponse.StatusCode);
            var allData = await allResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var allResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(allData);

            // One client holds each role, neither holds both.
            Assert.Empty(allResult.Items);

            var anyResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&{rolesFilter}&match=any", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, anyResponse.StatusCode);
            var anyData = await anyResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var anyResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(anyData);

            Assert.Contains(anyResult.Items, c => c.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.Contains(anyResult.Items, c => c.Client.Id == TestEntities.OrganizationOkernBorettslag.Id);
        }

        [Fact]
        public async Task ListClient_WithMultipleResourcesFilterAndFilterMatchAll_Returns200WithOnlyClientHoldingEveryFilterResource()
        {
            var client = CreateClient();

            var resourcesFilter = $"resources={TestData.MattilsynetBakeryService.RefId}&resources={TestData.SiriusSkattemelding.RefId}";

            var allResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&{resourcesFilter}&match=all", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, allResponse.StatusCode);
            var allData = await allResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var allResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(allData);

            // Only the bakery service is delegated on the client relationships, so no client covers
            // both filter resources.
            Assert.Empty(allResult.Items);

            var anyResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&{resourcesFilter}&match=any", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, anyResponse.StatusCode);
            var anyData = await anyResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var anyResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(anyData);

            var nordisClient = Assert.Single(anyResult.Items);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);
        }

        [Theory]
        [InlineData("roles=rettighetshaver&roles=finnes-ikke")]
        [InlineData("packages=urn:altinn:accesspackage:toll&packages=urn:altinn:accesspackage:finnes-ikke")]
        [InlineData("resources=app_mat_mattilsynet-baker-konditorvare&resources=finnes-ikke")]
        public async Task ListClient_WithUnknownValueBesideKnownValue_Returns200WithNoClientsInAllModeAndMatchingClientsInAnyMode(string filter)
        {
            var client = CreateClient();

            // No client can hold a value that does not exist, so all mode selects nobody.
            var allResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&{filter}&match=all", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, allResponse.StatusCode);
            var allData = await allResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var allResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(allData);
            Assert.Empty(allResult.Items);

            // Any mode still matches on the known value.
            var anyResponse = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&{filter}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, anyResponse.StatusCode);
            var anyData = await anyResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var anyResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(anyData);
            Assert.Contains(anyResult.Items, p => p.Client.Id == TestEntities.OrganizationNordisAS.Id);
        }

        [Fact]
        public async Task ListClient_WithUnknownMatchValue_Returns400WithInvalidMatchError()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&packages={PackageConstants.Customs.Entity.Urn}&match=sometimes", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            // match is declared as an enum in the api contracts, so model binding rejects an
            // unknown value before the action runs.
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Contains("match", data);
            Assert.Contains("sometimes", data);
        }
    }
    #endregion

    #region POST accessmanagement/api/v2/enduser/clientdelegations/clients/lookup

    /// <summary>
    /// <see cref="ClientDelegationController.LookupClients(Guid, ContractsV2.ClientLookupInputDto, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class LookupClients : IClassFixture<ApiFixture>
    {
        public LookupClients(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<LookupClients>(db =>
            {
                // Nordis holds the customs package directly and the salary package through the
                // accountant role, and has delegated a resource.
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

                // Orsta only holds the customs package.
                var rightholderFromOrstaToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationOrsta.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                // A client that is a person, looked up by person identifier.
                var rightholderFromKasperToVerdiq = new Assignment()
                {
                    FromId = TestEntities.PersonKasper.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                // A client that has assigned a role but not given any package or resource yet.
                var rightholderFromKarlstadToVerdiq = new Assignment()
                {
                    FromId = TestEntities.MainUnitKarlstad.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                // A subunit that has the party as its main unit. The role has no role packages and
                // carries no delegations, so it can never give the party access and is no client.
                var mainUnitFromSubunitKarlstadToVerdiq = new Assignment()
                {
                    FromId = TestEntities.SubunitKarlstad.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.HasAsRegistrationUnitBEDR,
                };

                db.Assignments.Add(rightholderFromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(rightholderFromOrstaToVerdiq);
                db.Assignments.Add(rightholderFromKasperToVerdiq);
                db.Assignments.Add(rightholderFromKarlstadToVerdiq);
                db.Assignments.Add(mainUnitFromSubunitKarlstadToVerdiq);

                db.AssignmentPackages.Add(new() { AssignmentId = rightholderFromNordisToVerdiq.Id, PackageId = PackageConstants.Customs });
                db.AssignmentPackages.Add(new() { AssignmentId = accountantFromNordisToVerdiq.Id, PackageId = PackageConstants.Customs });
                db.AssignmentPackages.Add(new() { AssignmentId = rightholderFromOrstaToVerdiq.Id, PackageId = PackageConstants.Customs });
                db.AssignmentPackages.Add(new() { AssignmentId = rightholderFromKasperToVerdiq.Id, PackageId = PackageConstants.Customs });

                db.AssignmentResources.Add(new()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                });

                db.SaveChanges();
            });
        }

        private static string NordisUuidUrn => $"urn:altinn:party:uuid:{TestEntities.OrganizationNordisAS.Id}";

        private static string NordisOrgUrn => $"urn:altinn:organization:identifier-no:{TestEntities.OrganizationNordisAS.Entity.OrganizationIdentifier}";

        private static string OrstaOrgUrn => $"urn:altinn:organization:identifier-no:{TestEntities.OrganizationOrsta.Entity.OrganizationIdentifier}";

        private static string KarlstadOrgUrn => $"urn:altinn:organization:identifier-no:{TestEntities.MainUnitKarlstad.Entity.OrganizationIdentifier}";

        private static string SubunitKarlstadOrgUrn => $"urn:altinn:organization:identifier-no:{TestEntities.SubunitKarlstad.Entity.OrganizationIdentifier}";

        private static string KasperPersonUrn => $"urn:altinn:person:identifier-no:{TestEntities.PersonKasper.Entity.PersonIdentifier}";

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient(string scope = AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ)
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim("scope", scope));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        private static Task<HttpResponseMessage> Lookup(HttpClient client, object payload)
            => client.PostAsJsonAsync($"{Route}/clients/lookup?party={TestEntities.OrganizationVerdiqAS.Id}", payload, TestContext.Current.CancellationToken);

        private static async Task<List<ContractsV2.ClientDto>> ReadClients(HttpResponseMessage response)
        {
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {data}");
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientDto>>(data);
            return [.. result.Items];
        }

        private static async Task<AltinnValidationProblemDetails> ReadValidationProblem(HttpResponseMessage response)
        {
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected BadRequest but got {response.StatusCode}. Body: {data}");
            return JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);
        }

        [Fact]
        public async Task LookupClients_ByPartyUuid_Returns200WithOnlyThatClient()
        {
            var response = await Lookup(CreateClient(), new { clients = new[] { NordisUuidUrn } });

            var nordisClient = Assert.Single(await ReadClients(response));
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);

            // Without other filters the client is returned with its full access, as in GET clients.
            Assert.Contains(nordisClient.Access, a => a.Role.Id == RoleConstants.Rightholder);
            var accountantAccess = Assert.Single(nordisClient.Access, a => a.Role.Id == RoleConstants.Accountant);
            Assert.Contains(accountantAccess.Packages, p => p.Id == PackageConstants.Customs.Id);
            Assert.Contains(accountantAccess.Resources, r => r.Id == TestData.MattilsynetBakeryService.Id);
        }

        [Fact]
        public async Task LookupClients_ByOrganizationNumber_Returns200WithOnlyThatClient()
        {
            var response = await Lookup(CreateClient(), new { clients = new[] { OrstaOrgUrn } });

            var orstaClient = Assert.Single(await ReadClients(response));
            Assert.Equal(TestEntities.OrganizationOrsta.Id, orstaClient.Client.Id);
        }

        [Fact]
        public async Task LookupClients_ByPersonIdentifier_Returns200WithOnlyThatClient()
        {
            var response = await Lookup(CreateClient(), new { clients = new[] { KasperPersonUrn } });

            var kasperClient = Assert.Single(await ReadClients(response));
            Assert.Equal(TestEntities.PersonKasper.Id, kasperClient.Client.Id);
        }

        [Fact]
        public async Task LookupClients_WithMixedIdentifierTypes_Returns200WithEveryMatchingClient()
        {
            var response = await Lookup(CreateClient(), new { clients = new[] { NordisUuidUrn, OrstaOrgUrn, KasperPersonUrn } });

            var clients = await ReadClients(response);
            Assert.Equal(3, clients.Count);
            Assert.Contains(clients, c => c.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.Contains(clients, c => c.Client.Id == TestEntities.OrganizationOrsta.Id);
            Assert.Contains(clients, c => c.Client.Id == TestEntities.PersonKasper.Id);
        }

        [Fact]
        public async Task LookupClients_WithSameClientByUuidAndOrganizationNumber_Returns200WithClientOnce()
        {
            var response = await Lookup(CreateClient(), new { clients = new[] { NordisUuidUrn, NordisOrgUrn } });

            var nordisClient = Assert.Single(await ReadClients(response));
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);
        }

        [Fact]
        public async Task LookupClients_WithIdentifiersThatAreNotClients_Returns200WithEmptyList()
        {
            // An unknown party, and a known party (the provider itself) that is not its own client.
            var response = await Lookup(CreateClient(), new
            {
                clients = new[]
                {
                    $"urn:altinn:party:uuid:{Guid.NewGuid()}",
                    $"urn:altinn:organization:identifier-no:{TestEntities.OrganizationVerdiqAS.Entity.OrganizationIdentifier}",
                },
            });

            Assert.Empty(await ReadClients(response));
        }

        [Theory]
        [InlineData("not-a-urn")]
        [InlineData("urn:altinn:party:uuid:not-a-uuid")]
        [InlineData("urn:altinn:organization:identifier-no:12345")]
        [InlineData("urn:altinn:person:identifier-no:12345678901")]
        [InlineData("urn:altinn:person:uuid:3f36376b-a013-442d-a84c-3d98c3ffb2a7")]
        [InlineData("urn:altinn:partyid:50001337")]
        public async Task LookupClients_WithMalformedOrUnsupportedUrn_Returns400PointingAtPositionWithoutTheValue(string invalidUrn)
        {
            var response = await Lookup(CreateClient(), new { clients = new[] { NordisUuidUrn, invalidUrn } });

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var problem = await ReadValidationProblem(response);

            var error = Assert.Single(problem.Errors);
            Assert.Equal(ValidationErrors.InvalidPartyUrn.ErrorCode, error.ErrorCode);
            Assert.Contains("/clients[1]", error.Paths);

            // The value can be a person identifier, so no part of the response repeats it.
            Assert.DoesNotContain(invalidUrn, data);
            Assert.DoesNotContain(invalidUrn[(invalidUrn.LastIndexOf(':') + 1)..], data);
        }

        [Fact]
        public async Task LookupClients_WithoutClients_Returns400()
        {
            var response = await Lookup(CreateClient(), new { clients = Array.Empty<string>() });

            var problem = await ReadValidationProblem(response);
            var error = Assert.Single(problem.Errors);
            Assert.Equal(ValidationErrors.EmptyList.ErrorCode, error.ErrorCode);
            Assert.Contains("/clients", error.Paths);
        }

        [Fact]
        public async Task LookupClients_WithClientsLeftOut_Returns400()
        {
            var response = await Lookup(CreateClient(), new { roles = new[] { "rettighetshaver" } });

            var problem = await ReadValidationProblem(response);
            var error = Assert.Single(problem.Errors);
            Assert.Equal(ValidationErrors.EmptyList.ErrorCode, error.ErrorCode);
        }

        [Fact]
        public async Task LookupClients_WithMoreClientsThanTheMaximum_Returns400()
        {
            var clients = Enumerable.Range(0, ContractsV2.ClientLookupInputDto.MaxClients + 1)
                .Select(_ => $"urn:altinn:party:uuid:{Guid.NewGuid()}")
                .ToArray();

            var response = await Lookup(CreateClient(), new { clients });

            var problem = await ReadValidationProblem(response);
            var error = Assert.Single(problem.Errors);
            Assert.Equal(ValidationErrors.TooManyValues.ErrorCode, error.ErrorCode);
            Assert.Contains("/clients", error.Paths);
        }

        [Fact]
        public async Task LookupClients_WithTheMaximumNumberOfClients_Returns200()
        {
            var clients = Enumerable.Range(0, ContractsV2.ClientLookupInputDto.MaxClients - 1)
                .Select(_ => $"urn:altinn:party:uuid:{Guid.NewGuid()}")
                .Append(NordisUuidUrn)
                .ToArray();

            var response = await Lookup(CreateClient(), new { clients });

            var nordisClient = Assert.Single(await ReadClients(response));
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);
        }

        [Fact]
        public async Task LookupClients_WithMoreEntriesThanTheMaximumForOneClient_Returns400()
        {
            // The maximum counts the values in the list, not the distinct clients they identify.
            var clients = Enumerable.Repeat(NordisUuidUrn, ContractsV2.ClientLookupInputDto.MaxClients + 1).ToArray();

            var response = await Lookup(CreateClient(), new { clients });

            var problem = await ReadValidationProblem(response);
            var error = Assert.Single(problem.Errors);
            Assert.Equal(ValidationErrors.TooManyValues.ErrorCode, error.ErrorCode);
        }

        [Theory]
        [InlineData("roles")]
        [InlineData("packages")]
        [InlineData("resources")]
        public async Task LookupClients_WithMoreFilterValuesThanTheMaximum_Returns400PointingAtTheFilter(string filter)
        {
            var values = Enumerable.Range(0, ContractsV2.ClientLookupInputDto.MaxFilterValues + 1).Select(i => $"value-{i}").ToArray();
            var payload = new Dictionary<string, object>
            {
                ["clients"] = new[] { NordisUuidUrn },
                [filter] = values,
            };

            var response = await Lookup(CreateClient(), payload);

            var problem = await ReadValidationProblem(response);
            var error = Assert.Single(problem.Errors);
            Assert.Equal(ValidationErrors.TooManyValues.ErrorCode, error.ErrorCode);
            Assert.Contains($"/{filter}", error.Paths);
        }

        [Fact]
        public async Task LookupClients_WithTheMaximumNumberOfFilterValues_Returns200()
        {
            var packages = Enumerable.Range(0, ContractsV2.ClientLookupInputDto.MaxFilterValues - 1)
                .Select(i => $"urn:altinn:accesspackage:unknown-{i}")
                .Append(PackageConstants.Customs.Entity.Urn)
                .ToArray();

            var response = await Lookup(CreateClient(), new { clients = new[] { NordisUuidUrn }, packages });

            var nordisClient = Assert.Single(await ReadClients(response));
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(-1)]
        public async Task LookupClients_WithMatchAsNumberOutsideAnyAndAll_Returns400PointingAtMatch(int match)
        {
            var payload = new Dictionary<string, object>
            {
                ["clients"] = new[] { NordisUuidUrn },
                ["packages"] = new[] { PackageConstants.Customs.Entity.Urn },
                ["match"] = match,
            };

            var response = await Lookup(CreateClient(), payload);

            var problem = await ReadValidationProblem(response);
            var error = Assert.Single(problem.Errors);
            Assert.Equal(ValidationErrors.ValueNotAllowed.ErrorCode, error.ErrorCode);
            Assert.Contains("/match", error.Paths);
        }

        [Fact]
        public async Task LookupClients_WithInvalidClientAndTooManyFilterValues_Returns400WithBothErrors()
        {
            var roles = Enumerable.Range(0, ContractsV2.ClientLookupInputDto.MaxFilterValues + 1).Select(i => $"role-{i}").ToArray();

            var response = await Lookup(CreateClient(), new { clients = new[] { "not-a-urn" }, roles });

            var problem = await ReadValidationProblem(response);
            Assert.Equal(2, problem.Errors.Count);
            Assert.Contains(problem.Errors, e => e.ErrorCode == ValidationErrors.InvalidPartyUrn.ErrorCode && e.Paths.Contains("/clients[0]"));
            Assert.Contains(problem.Errors, e => e.ErrorCode == ValidationErrors.TooManyValues.ErrorCode && e.Paths.Contains("/roles"));
        }

        [Fact]
        public async Task LookupClients_WithRolesFilter_Returns200WithLookedUpClientsHoldingRole()
        {
            var response = await Lookup(CreateClient(), new
            {
                clients = new[] { NordisOrgUrn, OrstaOrgUrn },
                roles = new[] { "regnskapsforer" },
            });

            // Both are looked up, only Nordis has assigned the accountant role.
            var nordisClient = Assert.Single(await ReadClients(response));
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);
            var access = Assert.Single(nordisClient.Access);
            Assert.Equal(RoleConstants.Accountant.Id, access.Role.Id);
        }

        [Fact]
        public async Task LookupClients_WithPackagesFilter_Returns200WithOnlyLookedUpClientsAndMatchedPackages()
        {
            var response = await Lookup(CreateClient(), new
            {
                clients = new[] { NordisOrgUrn, KasperPersonUrn },
                packages = new[] { PackageConstants.Customs.Entity.Urn },
            });

            // Orsta also holds the customs package, but is not looked up.
            var clients = await ReadClients(response);
            Assert.Equal(2, clients.Count);
            Assert.Contains(clients, c => c.Client.Id == TestEntities.OrganizationNordisAS.Id);
            Assert.Contains(clients, c => c.Client.Id == TestEntities.PersonKasper.Id);
            Assert.All(clients.SelectMany(c => c.Access).SelectMany(a => a.Packages), p => Assert.Equal(PackageConstants.Customs.Id, p.Id));
        }

        [Fact]
        public async Task LookupClients_WithResourcesFilter_Returns200WithLookedUpClientsHoldingResource()
        {
            var lookedUp = new[] { NordisOrgUrn, OrstaOrgUrn };

            var response = await Lookup(CreateClient(), new
            {
                clients = lookedUp,
                resources = new[] { TestData.MattilsynetBakeryService.RefId },
            });

            var nordisClient = Assert.Single(await ReadClients(response));
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);
            var resource = Assert.Single(nordisClient.Access.SelectMany(a => a.Resources));
            Assert.Equal(TestData.MattilsynetBakeryService.Id, resource.Id);

            // The client that holds the resource is left out when it is not looked up.
            var withoutHolder = await Lookup(CreateClient(), new
            {
                clients = new[] { OrstaOrgUrn },
                resources = new[] { TestData.MattilsynetBakeryService.RefId },
            });

            Assert.Empty(await ReadClients(withoutHolder));
        }

        [Fact]
        public async Task LookupClients_WithTwoClientsTwoPackagesAndMatchAll_Returns200WithOnlyClientHoldingBothShowingThosePackages()
        {
            var payload = new
            {
                clients = new[] { NordisOrgUrn, OrstaOrgUrn },
                packages = new[] { PackageConstants.AccountantSalary.Entity.Urn, PackageConstants.Customs.Entity.Urn },
                match = "all",
            };

            var response = await Lookup(CreateClient(), payload);

            // Nordis covers both packages: salary through the accountant role, customs directly.
            // Orsta only holds customs.
            var nordisClient = Assert.Single(await ReadClients(response));
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);

            var shownPackages = nordisClient.Access.SelectMany(a => a.Packages).Select(p => p.Id).ToHashSet();
            Assert.Equal([PackageConstants.AccountantSalary.Id, PackageConstants.Customs.Id], shownPackages.Order());

            // match never applies to clients: in any mode both looked up clients match.
            var anyResponse = await Lookup(CreateClient(), new { payload.clients, payload.packages, match = "any" });
            Assert.Equal(2, (await ReadClients(anyResponse)).Count);
        }

        [Theory]
        [InlineData("roles", "rettighetshaver")]
        [InlineData("packages", "urn:altinn:accesspackage:toll")]
        [InlineData("resources", "app_mat_mattilsynet-baker-konditorvare")]
        public async Task LookupClients_WithUnknownValueBesideKnownValue_Returns200WithNoClientsInAllModeAndTheClientInAnyMode(string filter, string knownValue)
        {
            var payload = new Dictionary<string, object>
            {
                ["clients"] = new[] { NordisUuidUrn },
                [filter] = new[] { knownValue, "finnes-ikke" },
                ["match"] = "all",
            };

            // No client can hold a value that does not exist, so all mode selects nobody.
            Assert.Empty(await ReadClients(await Lookup(CreateClient(), payload)));

            // Any mode still matches on the known value.
            payload["match"] = "any";
            var nordisClient = Assert.Single(await ReadClients(await Lookup(CreateClient(), payload)));
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);
        }

        [Fact]
        public async Task LookupClients_WithMatchAllAndOnlyClients_Returns200WithEveryLookedUpClient()
        {
            var response = await Lookup(CreateClient(), new { clients = new[] { NordisOrgUrn, OrstaOrgUrn }, match = "all" });

            Assert.Equal(2, (await ReadClients(response)).Count);
        }

        [Fact]
        public async Task LookupClients_WithoutReadScope_Returns403()
        {
            var response = await Lookup(CreateClient(AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_MYCLIENTS_READ), new { clients = new[] { NordisUuidUrn } });

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task LookupClients_ClientWithoutPackagesOrResources_Returns200WithClientAndEmptyAccess()
        {
            var response = await Lookup(CreateClient(), new { clients = new[] { KarlstadOrgUrn } });

            // The caller can tell a client that has given nothing from a party that is not a client.
            var karlstadClient = Assert.Single(await ReadClients(response));
            Assert.Equal(TestEntities.MainUnitKarlstad.Id, karlstadClient.Client.Id);
            var access = Assert.Single(karlstadClient.Access);
            Assert.Equal(RoleConstants.Rightholder.Id, access.Role.Id);
            Assert.Empty(access.Packages);
            Assert.Empty(access.Resources);
        }

        [Fact]
        public async Task LookupClients_ClientWithoutPackagesOrResourcesAndRolesFilter_Returns200WithClientWhenRoleMatches()
        {
            var matching = await Lookup(CreateClient(), new { clients = new[] { KarlstadOrgUrn }, roles = new[] { "rettighetshaver" } });
            var karlstadClient = Assert.Single(await ReadClients(matching));
            Assert.Equal(TestEntities.MainUnitKarlstad.Id, karlstadClient.Client.Id);

            var notMatching = await Lookup(CreateClient(), new { clients = new[] { KarlstadOrgUrn }, roles = new[] { "regnskapsforer" } });
            Assert.Empty(await ReadClients(notMatching));
        }

        [Fact]
        public async Task LookupClients_ClientWithoutPackagesOrResourcesAndPackagesOrResourcesFilter_Returns200WithEmptyList()
        {
            // With a packages or resources filter the client has to hold a match.
            var byPackage = await Lookup(CreateClient(), new { clients = new[] { KarlstadOrgUrn }, packages = new[] { PackageConstants.Customs.Entity.Urn } });
            Assert.Empty(await ReadClients(byPackage));

            var byResource = await Lookup(CreateClient(), new { clients = new[] { KarlstadOrgUrn }, resources = new[] { TestData.MattilsynetBakeryService.RefId } });
            Assert.Empty(await ReadClients(byResource));
        }

        [Fact]
        public async Task LookupClients_PartyWithRoleThatCannotGiveAccess_Returns200WithEmptyList()
        {
            // A role without role packages, other than rightholder, never makes the party a client,
            // also not with empty access.
            var response = await Lookup(CreateClient(), new { clients = new[] { SubunitKarlstadOrgUrn } });
            Assert.Empty(await ReadClients(response));

            var byRole = await Lookup(CreateClient(), new { clients = new[] { SubunitKarlstadOrgUrn }, roles = new[] { RoleConstants.HasAsRegistrationUnitBEDR.Entity.Urn } });
            Assert.Empty(await ReadClients(byRole));
        }

        [Fact]
        public async Task GetClients_WithoutFilters_Returns200WithEveryClientIncludingClientWithoutPackagesOrResources()
        {
            var response = await CreateClient().GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);

            var clients = await ReadClients(response);
            Assert.Equal(4, clients.Count);
            Assert.DoesNotContain(clients, c => c.Client.Id == TestEntities.SubunitKarlstad.Id);

            var karlstadClient = Assert.Single(clients, c => c.Client.Id == TestEntities.MainUnitKarlstad.Id);
            var access = Assert.Single(karlstadClient.Access);
            Assert.Equal(RoleConstants.Rightholder.Id, access.Role.Id);
            Assert.Empty(access.Packages);
            Assert.Empty(access.Resources);
        }

        [Fact]
        public async Task GetClients_WithPackagesFilter_Returns200WithoutClientWithoutPackagesOrResources()
        {
            var response = await CreateClient().GetAsync($"{Route}/clients?party={TestEntities.OrganizationVerdiqAS.Id}&packages={PackageConstants.Customs.Entity.Urn}", TestContext.Current.CancellationToken);

            var clients = await ReadClients(response);
            Assert.Equal(3, clients.Count);
            Assert.DoesNotContain(clients, c => c.Client.Id == TestEntities.MainUnitKarlstad.Id);
        }

        [Fact]
        public async Task GetClientsV1_WithoutFilters_StillLeavesOutClientWithoutPackages()
        {
            // v1 is not changed: it only lists clients whose roles give at least one package.
            var response = await CreateClient().GetAsync($"accessmanagement/api/v1/enduser/clientdelegations/clients?party={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {data}");
            var clients = JsonSerializer.Deserialize<PaginatedResult<Altinn.Authorization.Api.Contracts.AccessManagement.ClientDto>>(data).Items.ToList();
            Assert.Equal(3, clients.Count);
            Assert.DoesNotContain(clients, c => c.Client.Id == TestEntities.MainUnitKarlstad.Id);
        }
    }

    /// <summary>
    /// <see cref="ClientDelegationController.LookupClients(Guid, ContractsV2.ClientLookupInputDto, CancellationToken)"/>
    /// when the user is not authorized for client administration on the party.
    /// </summary>
    [IntegrationTest]
    public class LookupClientsWithoutClientAdministrationAccess : IClassFixture<ApiFixture>
    {
        public LookupClientsWithoutClientAdministrationAccess(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.ConfigureServices(services =>
            {
                services.AddSingleton<IPDP, DenyPdp>();
            });
        }

        public ApiFixture Fixture { get; }

        [Fact]
        public async Task LookupClients_WhenPolicyDeniesClientAdministration_Returns403()
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim("scope", AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

            var response = await client.PostAsJsonAsync(
                $"{Route}/clients/lookup?party={TestEntities.OrganizationVerdiqAS.Id}",
                new { clients = new[] { $"urn:altinn:party:uuid:{TestEntities.OrganizationNordisAS.Id}" } },
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        private sealed class DenyPdp : IPDP
        {
            public Task<XacmlJsonResponse> GetDecisionForRequest(XacmlJsonRequestRoot xacmlJsonRequest, CancellationToken cancellationToken)
                => Task.FromResult(new XacmlJsonResponse { Response = [new XacmlJsonResult { Decision = "Deny" }] });

            public Task<XacmlJsonResponse> GetDecisionForRequest(XacmlJsonRequestRoot xacmlJsonRequest)
                => GetDecisionForRequest(xacmlJsonRequest, CancellationToken.None);

            public Task<bool> GetDecisionForUnvalidateRequest(XacmlJsonRequestRoot xacmlJsonRequest, ClaimsPrincipal user, CancellationToken cancellationToken)
                => Task.FromResult(false);

            public Task<bool> GetDecisionForUnvalidateRequest(XacmlJsonRequestRoot xacmlJsonRequest, ClaimsPrincipal user)
                => Task.FromResult(false);
        }
    }
    #endregion

    #region GET accessmanagement/api/v2/enduser/clientdelegations/agents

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
                var agentFromNordisToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                var accountantFromVerdiqToNordis = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.OrganizationNordisAS.Id,
                    RoleId = RoleConstants.Accountant,
                };

                var assignmentResourceAccountant = new AssignmentResource()
                {
                    AssignmentId = accountantFromVerdiqToNordis.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                var delegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromVerdiqToNordis.Id,
                    ToId = agentFromNordisToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationNordisAS.Id,
                };

                var delegationResourceToPaula = new DelegationResource()
                {
                    DelegationId = delegationToPaula.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    AssignmentResourceId = assignmentResourceAccountant.Id,
                };

                db.Assignments.Add(agentFromNordisToPaula);
                db.Assignments.Add(accountantFromVerdiqToNordis);
                db.AssignmentResources.Add(assignmentResourceAccountant);
                db.Delegations.Add(delegationToPaula);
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
                claims.Add(new Claim("scope", AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task ListAgent_ForPersonWithAgentAssignment_Returns200WithAgentConnection()
        {
            var client = CreateClient();
            var response = await client.GetAsync($"{Route}/agents?party={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.AgentDto>>(data);

            var connection = result.Items.FirstOrDefault(p => p.Agent.Id == TestEntities.PersonPaula);
            Assert.NotNull(connection);
            Assert.Equal(TestEntities.PersonPaula.Id, connection.Agent.Id);

            var access = connection.Access.FirstOrDefault(r => r.Role.Id == RoleConstants.Agent);
            Assert.NotNull(access);
            Assert.Empty(access.Packages);
            Assert.Empty(access.Resources);
        }

        [Fact]
        public async Task ListAgent_ForAgentWithDelegatedResource_Returns200WithResourcesPerRole()
        {
            var client = CreateClient();
            var response = await client.GetAsync($"{Route}/agents?party={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.AgentDto>>(data);

            var connection = result.Items.FirstOrDefault(p => p.Agent.Id == TestEntities.PersonPaula);
            Assert.NotNull(connection);

            var accountantAccess = connection.Access.FirstOrDefault(r => r.Role.Id == RoleConstants.Accountant);
            Assert.NotNull(accountantAccess);
            Assert.Empty(accountantAccess.Packages);

            var resource = Assert.Single(accountantAccess.Resources);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, resource.Id);
            Assert.Equal(TestData.MattilsynetBakeryService.RefId, resource.RefId);
        }
    }
    #endregion

    #region POST accessmanagement/api/v2/enduser/clientdelegations/agents

    /// <summary>
    /// <see cref="ClientDelegationController.AddAgent(Guid, Guid?, AccessManagement.Api.Enduser.Models.PersonInput?, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class AddAgent : IClassFixture<ApiFixture>
    {
        public AddAgent(ApiFixture fixture)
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
            var response = await client.PostAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&agent={TestEntities.OrganizationNordisAS}", null, TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);

            // Ensure proper error returned
            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.DisallowedEntityType.ErrorCode, error.ErrorCode);
                Assert.Contains("$QUERY/agent", error.Paths);
            });
        }

        [Fact]
        public async Task AddAgent_WithUnknownAgent_Returns400WithAgentQueryPointer()
        {
            var client = CreateClient();
            var response = await client.PostAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&agent={Guid.NewGuid()}", null, TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);

            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.EntityNotExists.ErrorCode, error.ErrorCode);
                Assert.Contains("QUERY/agent", error.Paths);
                Assert.DoesNotContain("QUERY/to", error.Paths);
            });
        }

        [Fact]
        public async Task AddAgent_PermittedEntityTypeAgentSystemUser_Returns200AndAddsAgentSystemUser()
        {
            var client = CreateClient();
            var response = await client.PostAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&agent={TestEntities.SystemUserClient}", null, TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var getAgents = await client.GetAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS.Id}", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, getAgents.StatusCode);
            var getAgentsData = await getAgents.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.AgentDto>>(getAgentsData);

            var agent = result.Items.FirstOrDefault(p => p.Agent.Id == TestEntities.SystemUserClient);
            Assert.NotNull(agent);
        }
    }

    #endregion

    #region DELETE accessmanagement/api/v2/enduser/clientdelegations/agents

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

                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);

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
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}",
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

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            // Verify Delegation exists
            var getDelegationsToAgent = await client.GetAsync($"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&agent={TestEntities.PersonPaula}", TestContext.Current.CancellationToken);
            var delegationsToAgentPayload = await getDelegationsToAgent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var delegationToAgentResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientPackagesDto>>(delegationsToAgentPayload);

            Assert.NotEmpty(delegationToAgentResult.Items);

            // Delete Delegation without cascade
            var deleteResponse = await client.DeleteAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&agent={TestEntities.PersonPaula}&cascade=false", TestContext.Current.CancellationToken);
            var deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, deleteResponse.StatusCode);

            // Ensure proper error returned
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(deleteResponsePayload, SerializerOptions);
            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.DelegationHasActiveConnections.ErrorCode, error.ErrorCode);
            });

            // Delete with cascade true
            deleteResponse = await client.DeleteAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}&agent={TestEntities.PersonPaula}&cascade=true", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

            // Ensure Agent is deleted
            var getAgents = await client.GetAsync($"{Route}/agents?party={TestEntities.OrganizationVerdiqAS}", TestContext.Current.CancellationToken);
            var getAgentsPayload = await getAgents.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var agentResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.AgentDto>>(getAgentsPayload);

            Assert.Equal(HttpStatusCode.OK, getAgents.StatusCode);
            Assert.Empty(agentResult.Items);
        }
    }
    #endregion

    #region DELETE accessmanagement/api/v2/enduser/clientdelegations/agents/clients

    /// <summary>
    /// <see cref="ClientDelegationController.RemoveAgentsClient(Guid, Guid, Guid, bool, CancellationToken)"/>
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
            var client = CreateClient();
            var response = await client.DeleteAsync($"{Route}/agents/clients?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            // Ensure proper error returned
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);
            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.DelegationHasActiveConnections.ErrorCode, error.ErrorCode);
            });
        }

        [Fact]
        public async Task RemoveAgentsClientWithExistingDelegations_WithCascadeTrue_Returns204AndRemovesDelegation()
        {
            var client = CreateClient();

            // Ensure delegation exists
            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .Where(a => a.To.ToId == TestEntities.PersonOrjan)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.NotNull(delegation);
            });

            var response = await client.DeleteAsync($"{Route}/agents/clients?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonOrjan}&cascade=true", TestContext.Current.CancellationToken);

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

                var assignmentPackageCustoms = new AssignmentPackage()
                {
                    AssignmentId = rightholderFromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs.Id,
                };

                var rolePackage = db.RolePackages.FirstOrDefault(r => r.RoleId == RoleConstants.Accountant && r.PackageId == PackageConstants.AccountantWithSigningRights);

                var rightholderDelegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = rightholderFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var accountantDelegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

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
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Assignments.Add(agentFromVerdiqToOrjan);
                db.AssignmentPackages.Add(assignmentPackageCustoms);
                db.Delegations.Add(rightholderDelegationToPaula);
                db.Delegations.Add(accountantDelegationToPaula);
                db.Delegations.Add(rightholderDelegationToOrjan);
                db.Delegations.Add(accountantDelegationToOrjan);
                db.DelegationPackages.Add(new()
                {
                    DelegationId = rightholderDelegationToPaula.Id,
                    AssignmentPackageId = assignmentPackageCustoms.Id,
                    PackageId = PackageConstants.Customs.Id,
                });
                db.DelegationPackages.Add(new()
                {
                    DelegationId = accountantDelegationToPaula.Id,
                    RolePackageId = rolePackage.Id,
                    PackageId = PackageConstants.AccountantWithSigningRights.Id,
                });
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
        public async Task RemoveAgentsClientWithDelegationsAcrossRoles_WithCascadeFalse_Returns400WithOneErrorPerPackage()
        {
            var client = CreateClient();
            var response = await client.DeleteAsync($"{Route}/agents/clients?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);
            Assert.Equal(2, problem.Errors.Count);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.DelegationHasActiveConnections.ErrorCode, error.ErrorCode);
            });
            Assert.Single(problem.Errors, e => e.Extensions.ContainsKey(PackageConstants.Customs.Id.ToString()));
            Assert.Single(problem.Errors, e => e.Extensions.ContainsKey(PackageConstants.AccountantWithSigningRights.Id.ToString()));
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

            var response = await client.DeleteAsync($"{Route}/agents/clients?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonOrjan}&cascade=true", TestContext.Current.CancellationToken);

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

    #region POST accessmanagement/api/v2/enduser/clientdelegations/agents/accesspackages

    /// <summary>
    /// <see cref="ClientDelegationController.DelegateAccessPackageToAgent(Guid, Guid, Guid, DelegationBatchInputDto, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DelegateAccessPackageToAgent : IClassFixture<ApiFixture>
    {
        public DelegateAccessPackageToAgent(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DelegateAccessPackageToAgent>(db =>
            {
                var rightholderfromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Rightholder,
                };

                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);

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
        public async Task DelegateAccessPackageToAgent_WithValidInput_Returns200WithDelegationResult()
        {
            var client = CreateClient();

            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}",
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

            var getDelegationsToAgent = await client.GetAsync($"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&agent={TestEntities.PersonPaula}", TestContext.Current.CancellationToken);
            var delegationsToAgentPayload = await getDelegationsToAgent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var delegationToAgentResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientPackagesDto>>(delegationsToAgentPayload);

            Assert.NotEmpty(delegationToAgentResult.Items);

            var agentAccess = delegationToAgentResult.Items.FirstOrDefault();
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, agentAccess.Client.Id);
            Assert.Equal(RoleConstants.Rightholder.Entity.Code, agentAccess.Access.FirstOrDefault()?.Role?.Code);
            Assert.Equal(PackageConstants.Customs.Entity.Urn, agentAccess.Access.FirstOrDefault()?.Packages?.FirstOrDefault().Urn);

            var getDelegationFromClient = await client.GetAsync($"{Route}/clients/accesspackages?party={TestEntities.OrganizationVerdiqAS.Id}&client={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);
            var delegationsFromClientPayload = await getDelegationFromClient.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var delegationsFromClientResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.AgentPackagesDto>>(delegationsFromClientPayload);

            Assert.NotEmpty(delegationsFromClientResult.Items);

            var accessToClient = delegationsFromClientResult.Items.FirstOrDefault();
            Assert.Equal(TestEntities.PersonPaula.Id, accessToClient.Agent.Id);
            Assert.Equal(RoleConstants.Rightholder.Entity.Code, accessToClient.Access.FirstOrDefault()?.Role?.Code);
            Assert.Equal(PackageConstants.Customs.Entity.Urn, accessToClient.Access.FirstOrDefault()?.Packages?.FirstOrDefault().Urn);
        }

        [Fact]
        public async Task DelegateAccessPackageToAgent_WithUnknownClientAndAgent_Returns400WithClientAndAgentQueryPointers()
        {
            var client = CreateClient();

            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&client={Guid.NewGuid()}&agent={Guid.NewGuid()}",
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
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);

            Assert.Equal(2, problem.Errors.Count);
            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/client"));
            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/agent"));
            Assert.DoesNotContain(problem.Errors, e => e.Paths.Contains("$QUERY/from") || e.Paths.Contains("$QUERY/to"));
        }

        [Fact]
        public async Task DelegateAccessPackageToAgent_WithPersonWithoutAgentAssignment_Returns400WithAgentQueryPointer()
        {
            var client = CreateClient();

            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonOrjan}",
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
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);

            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.MissingAssignment.ErrorCode, error.ErrorCode);
                Assert.Contains("$QUERY/agent", error.Paths);
            });
        }
    }

    /// <summary>
    /// Repeated entries in one batch and concurrent package and resource delegations for the same
    /// client and agent must all land on one delegation row instead of failing on its unique index.
    /// </summary>
    [IntegrationTest]
    public class DelegateToAgentWithRepeatedAndConcurrentRequests : IClassFixture<ApiFixture>
    {
        public DelegateToAgentWithRepeatedAndConcurrentRequests(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DelegateToAgentWithRepeatedAndConcurrentRequests>(SeedAccountantClientWithAgents);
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
        public async Task DelegateAccessPackage_WithRepeatedRoleAndPackageInPayload_Returns200WithSingleDelegationPackage()
        {
            var client = CreateClient();

            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonOrjan}",
                new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn, PackageConstants.Customs.Entity.Urn]
                        },
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var result = JsonSerializer.Deserialize<List<DelegationDto>>(data);
            Assert.Equal(3, result.Count);
            Assert.Single(result, r => r.Changed);

            // One delegation and one delegation package row despite the repeated entries.
            await Fixture.QueryDb(static async db =>
            {
                var delegations = await db.Delegations
                    .Include(d => d.DelegationPackages)
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id && d.To.ToId == TestEntities.PersonOrjan.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);

                var delegation = Assert.Single(delegations);
                var delegationPackage = Assert.Single(delegation.DelegationPackages);
                Assert.Equal(PackageConstants.Customs.Id, delegationPackage.PackageId);
            });
        }

        /// <summary>
        /// A package and a resource delegation for a client and agent without a delegation run at the same time.
        /// The barrier holds both first saves until both have read the missing delegation, so both stage a new
        /// delegation row and one of them is certain to hit the unique index. Expects the losing call to clear its
        /// change tracker, read the committed delegation instead of creating it again, and succeed.
        /// </summary>
        [Fact]
        public async Task DelegatePackageAndResource_RacingToCreateDelegation_RetriesOnCommittedDelegation()
        {
            using var barrier = new SaveBarrier(participants: 2, Timeout);
            var (packages, packagesProbe) = InScope(
                barrier,
                service => service.DelegateAccessPackageToAgent(
                    TestEntities.OrganizationVerdiqAS,
                    TestEntities.OrganizationNordisAS,
                    TestEntities.PersonPaula,
                    new DelegationBatchInputDto()
                    {
                        Values = [new() { Role = RoleConstants.Accountant.Entity.Code, Packages = [PackageConstants.Customs.Entity.Urn] }]
                    },
                    ClientDelegationParameterNames.V2,
                    TestContext.Current.CancellationToken));
            var (resources, resourcesProbe) = InScope(
                barrier,
                service => service.DelegateResourceToAgent(
                    TestEntities.OrganizationVerdiqAS,
                    TestEntities.OrganizationNordisAS,
                    TestEntities.PersonPaula,
                    new ContractsV2.ResourceDelegationBatchInputDto()
                    {
                        Values = [new() { Role = RoleConstants.Accountant.Entity.Code, Resources = [TestData.MattilsynetBakeryService.RefId] }]
                    },
                    TestContext.Current.CancellationToken));

            await Task.WhenAll(packages, resources).WaitAsync(Timeout, TestContext.Current.CancellationToken);
            Assert.False((await packages).IsProblem, (await packages).Problem?.Detail);
            Assert.False((await resources).IsProblem, (await resources).Problem?.Detail);

            var probes = new[] { await packagesProbe, await resourcesProbe };

            // Both calls read the delegation as missing and staged a new row before either saved.
            Assert.All(probes, p => Assert.Single(p.Saves.First().OfType<Altinn.AccessMgmt.PersistenceEF.Models.Delegation>()));

            // Exactly one call lost the race on the delegation's unique index.
            var loser = Assert.Single(probes, p => !p.Failures.IsEmpty);
            var winner = Assert.Single(probes, p => p.Failures.IsEmpty);
            var conflict = Assert.IsType<PostgresException>(Assert.Single(loser.Failures).InnerException);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, conflict.SqlState);
            Assert.Equal(DelegationUniqueIndex, conflict.ConstraintName);
            Assert.Single(winner.Saves);

            // The retry found the committed delegation instead of staging it again.
            Assert.Equal(2, loser.Saves.Count);
            Assert.Empty(loser.Saves.Last().OfType<Altinn.AccessMgmt.PersistenceEF.Models.Delegation>());

            await Fixture.QueryDb(static async db =>
            {
                var delegations = await db.Delegations
                    .Include(d => d.DelegationPackages)
                    .Include(d => d.DelegationResources)
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id && d.To.ToId == TestEntities.PersonPaula.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);

                var delegation = Assert.Single(delegations);
                Assert.Equal(PackageConstants.Customs.Id, Assert.Single(delegation.DelegationPackages).PackageId);
                Assert.Equal(TestData.MattilsynetBakeryService.Id, Assert.Single(delegation.DelegationResources).ResourceId);
            });
        }

        /// <summary>
        /// Runs the operation on a thread of its own, with its own scope and therefore its own connection, and
        /// attaches the barrier to that scope's context.
        /// </summary>
        private (Task<T> Result, Task<SaveProbe> Probe) InScope<T>(SaveBarrier barrier, Func<IClientDelegationService, Task<T>> operation)
        {
            var probe = new TaskCompletionSource<SaveProbe>(TaskCreationOptions.RunContinuationsAsynchronously);
            var result = Task.Run(async () =>
            {
                using var scope = Fixture.Services.CreateEFScope(TestAudit);
                probe.SetResult(barrier.Attach(scope.ServiceProvider.GetRequiredService<AppDbContext>()));
                return await operation(scope.ServiceProvider.GetRequiredService<IClientDelegationService>());
            });

            return (result, probe.Task);
        }
    }

    /// <summary>
    /// Every save fails on the delegation's unique index, as if another request kept committing the delegation
    /// first. Expects the delegate endpoints to give up after three attempts and answer 409 Conflict with
    /// <see cref="Problems.ConcurrentPersistenceConflict"/>, and nothing to be saved.
    /// </summary>
    [IntegrationTest]
    public class DelegateToAgentWithPersistentConflict : IClassFixture<ApiFixture>
    {
        public DelegateToAgentWithPersistentConflict(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.ConfigureServices(services =>
            {
                services.AddSingleton(new FailEverySave(DelegationUniqueIndex) { Enabled = false });
                services.AddScoped(sp =>
                {
                    var db = sp.GetRequiredService<AppDbContextFactory>().CreateDbContext();
                    sp.GetRequiredService<FailEverySave>().Attach(db);
                    return db;
                });
            });
            Fixture.EnsureSeedOnce<DelegateToAgentWithPersistentConflict>(SeedAccountantClientWithAgents);
        }

        public ApiFixture Fixture { get; }

        private FailEverySave Conflict => Fixture.Services.GetRequiredService<FailEverySave>();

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
        public async Task DelegateAccessPackage_WhenEverySaveConflicts_Returns409AfterThreeAttempts()
        {
            await AssertConflictAfterThreeAttempts(client => client.PostAsJsonAsync(
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}",
                new DelegationBatchInputDto()
                {
                    Values = [new() { Role = RoleConstants.Accountant.Entity.Code, Packages = [PackageConstants.Customs.Entity.Urn] }]
                },
                TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task DelegateResource_WhenEverySaveConflicts_Returns409AfterThreeAttempts()
        {
            await AssertConflictAfterThreeAttempts(client => client.PostAsJsonAsync(
                $"{Route}/agents/resources?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}",
                new ContractsV2.ResourceDelegationBatchInputDto()
                {
                    Values = [new() { Role = RoleConstants.Accountant.Entity.Code, Resources = [TestData.MattilsynetBakeryService.RefId] }]
                },
                TestContext.Current.CancellationToken));
        }

        private async Task AssertConflictAfterThreeAttempts(Func<HttpClient, Task<HttpResponseMessage>> send)
        {
            var client = CreateClient();
            var attemptsBefore = Conflict.Attempts;

            HttpResponseMessage response;
            Conflict.Enabled = true;
            try
            {
                response = await send(client);
            }
            finally
            {
                Conflict.Enabled = false;
            }

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            var problem = JsonSerializer.Deserialize<AltinnProblemDetails>(data, SerializerOptions);
            Assert.Equal(Problems.ConcurrentPersistenceConflict.ErrorCode, problem.ErrorCode);
            Assert.Equal(3, Conflict.Attempts - attemptsBefore);

            await Fixture.QueryDb(static async db =>
            {
                Assert.False(await db.Delegations.AnyAsync(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id, TestContext.Current.CancellationToken));
            });
        }
    }

    /// <summary>
    /// Nordis is an accounting client of Verdiq, with the customs package and the bakery service as a single
    /// resource. Paula and Ørjan are agents of Verdiq without any delegations.
    /// </summary>
    private static void SeedAccountantClientWithAgents(AppDbContext db)
    {
        var accountantFromNordisToVerdiq = new Assignment()
        {
            FromId = TestEntities.OrganizationNordisAS.Id,
            ToId = TestEntities.OrganizationVerdiqAS.Id,
            RoleId = RoleConstants.Accountant,
        };

        db.Assignments.Add(accountantFromNordisToVerdiq);
        db.Assignments.Add(new Assignment()
        {
            FromId = TestEntities.OrganizationVerdiqAS.Id,
            ToId = TestEntities.PersonPaula,
            RoleId = RoleConstants.Agent,
        });
        db.Assignments.Add(new Assignment()
        {
            FromId = TestEntities.OrganizationVerdiqAS.Id,
            ToId = TestEntities.PersonOrjan,
            RoleId = RoleConstants.Agent,
        });

        db.AssignmentPackages.Add(new()
        {
            AssignmentId = accountantFromNordisToVerdiq.Id,
            PackageId = PackageConstants.Customs.Id,
        });

        db.AssignmentResources.Add(new AssignmentResource()
        {
            AssignmentId = accountantFromNordisToVerdiq.Id,
            ResourceId = TestData.MattilsynetBakeryService.Id,
            PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
            PolicyVersion = "1.0",
        });

        db.SaveChanges();
    }

    #endregion

    #region POST accessmanagement/api/v2/enduser/clientdelegations/agents/accesspackages/delete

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

                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(rightholderfromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);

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
                $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}",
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

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            // Delete Delegation
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Route}/agents/accesspackages/delete?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}")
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
            Assert.NotEmpty(deleteResult);
            Assert.True(deleteResult.All(d => d.Changed));

            // Verify Delegation deleted
            var getDelegationsToAgent = await client.GetAsync($"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&agent={TestEntities.PersonPaula}", TestContext.Current.CancellationToken);
            var delegationsToAgentPayload = await getDelegationsToAgent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var delegationToAgentResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientPackagesDto>>(delegationsToAgentPayload);

            Assert.Empty(delegationToAgentResult.Items);
        }

        [Fact]
        public async Task DeleteAccessPackageToAgent_WithUnknownPartyClientAndAgent_Returns400WithV2QueryPointers()
        {
            var client = CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Route}/agents/accesspackages/delete?party={Guid.NewGuid()}&client={Guid.NewGuid()}&agent={Guid.NewGuid()}")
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
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);

            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/party"));
            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/client"));
            Assert.Contains(problem.Errors, e => e.Paths.Contains("$QUERY/agent"));
            Assert.DoesNotContain(problem.Errors, e => e.Paths.Contains("$QUERY/from") || e.Paths.Contains("$QUERY/to"));
        }
    }
    #endregion

    #region POST accessmanagement/api/v2/enduser/clientdelegations/my/clients/accesspackages/delete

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
        public async Task DeleteMyClientAccessPackages_WithUnknownProviderAndClient_Returns400WithProviderAndClientQueryPointers()
        {
            var client = CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Route}/my/clients/accesspackages/delete?provider={Guid.NewGuid()}&client={Guid.NewGuid()}")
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
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);

            Assert.Contains(problem.Errors, e => e.Paths.Contains("$QUERY/provider"));
            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/client"));
            Assert.DoesNotContain(problem.Errors, e => e.Paths.Contains("$QUERY/party") || e.Paths.Contains("$QUERY/from") || e.Paths.Contains("$QUERY/to") || e.Paths.Contains("$QUERY/agent"));
        }
    }

    /// <summary>
    /// <see cref="ClientDelegationController.DeleteAgentAccessPackage(Guid, Guid, Guid, DelegationBatchInputDto, CancellationToken)"/>
    /// Batch removal spanning multiple roles, where each role empties its own delegation.
    /// </summary>
    [IntegrationTest]
    public class DeleteAgentAccessPackagesAcrossRoles : IClassFixture<ApiFixture>
    {
        public DeleteAgentAccessPackagesAcrossRoles(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteAgentAccessPackagesAcrossRoles>(db =>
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

                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                var assignmentPackageCustoms = new AssignmentPackage()
                {
                    AssignmentId = rightholderFromNordisToVerdiq.Id,
                    PackageId = PackageConstants.Customs.Id,
                };

                // Each role has its own delegation to Paula carrying a single package.
                var rightholderDelegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = rightholderFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var accountantDelegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var rolePackage = db.RolePackages.FirstOrDefault(r => r.RoleId == RoleConstants.Accountant && r.PackageId == PackageConstants.AccountantWithSigningRights);
                var rightholderDelegationPackage = new DelegationPackage()
                {
                    DelegationId = rightholderDelegationToPaula.Id,
                    AssignmentPackageId = assignmentPackageCustoms.Id,
                    PackageId = PackageConstants.Customs.Id,
                };

                var accountantDelegationPackage = new DelegationPackage()
                {
                    DelegationId = accountantDelegationToPaula.Id,
                    RolePackageId = rolePackage.Id,
                    PackageId = PackageConstants.AccountantWithSigningRights.Id,
                };

                db.Assignments.Add(rightholderFromNordisToVerdiq);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.AssignmentPackages.Add(assignmentPackageCustoms);
                db.Delegations.Add(rightholderDelegationToPaula);
                db.Delegations.Add(accountantDelegationToPaula);
                db.DelegationPackages.Add(rightholderDelegationPackage);
                db.DelegationPackages.Add(accountantDelegationPackage);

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
        public async Task DeleteAccessPackages_WithBatchEmptyingTwoDelegationsAcrossRoles_Returns200WithBothDelegationsRemoved()
        {
            var client = CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Route}/agents/accesspackages/delete?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}")
            {
                Content = JsonContent.Create(new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Rightholder.Entity.Code,
                            Packages = [PackageConstants.Customs.Entity.Urn],
                        },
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
            Assert.Equal(2, deleteResult.Count);
            Assert.True(deleteResult.All(d => d.Changed));

            // Both delegations were emptied by their own role in the batch, so both must be removed.
            await Fixture.QueryDb(static async db =>
            {
                var delegations = await db.Delegations
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id && d.To.ToId == TestEntities.PersonPaula.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);

                Assert.Empty(delegations);
            });
        }
    }

    /// <summary>
    /// <see cref="ClientDelegationController.DeleteAgentAccessPackage(Guid, Guid, Guid, DelegationBatchInputDto, CancellationToken)"/>
    /// Removal of a package whose RolePackage rows are entity variant scoped, with one row per client unit type.
    /// </summary>
    [IntegrationTest]
    public class DeleteAgentAccessPackagesWithVariantScopedRolePackage : IClassFixture<ApiFixture>
    {
        public DeleteAgentAccessPackagesWithVariantScopedRolePackage(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteAgentAccessPackagesWithVariantScopedRolePackage>(db =>
            {
                var businessManagerFromOkernToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationOkernBorettslag.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.BusinessManager,
                };

                var businessManagerFromSolsidenToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationSolsidenSameie.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.BusinessManager,
                };

                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                db.Assignments.Add(businessManagerFromOkernToVerdiq);
                db.Assignments.Add(businessManagerFromSolsidenToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);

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
        public async Task DeleteAccessPackages_WithVariantScopedRolePackageRows_Returns200WithRemovedDelegationForEachClientVariant()
        {
            var client = CreateClient();
            var payload = new DelegationBatchInputDto()
            {
                Values = [
                    new()
                    {
                        Role = RoleConstants.BusinessManager.Entity.Code,
                        Packages = [PackageConstants.BusinessManagerRealEstate.Entity.Urn]
                    }
                ]
            };

            // The BRL and ESEK clients hold the same package through different variant scoped RolePackage rows.
            Guid[] clientOrgs = [TestEntities.OrganizationOkernBorettslag.Id, TestEntities.OrganizationSolsidenSameie.Id];
            foreach (var clientOrg in clientOrgs)
            {
                var delegateResponse = await client.PostAsJsonAsync(
                    $"{Route}/agents/accesspackages?party={TestEntities.OrganizationVerdiqAS}&client={clientOrg}&agent={TestEntities.PersonPaula}",
                    payload,
                    TestContext.Current.CancellationToken
                );

                Assert.Equal(HttpStatusCode.OK, delegateResponse.StatusCode);
            }

            foreach (var clientOrg in clientOrgs)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, $"{Route}/agents/accesspackages/delete?party={TestEntities.OrganizationVerdiqAS}&client={clientOrg}&agent={TestEntities.PersonPaula}")
                {
                    Content = JsonContent.Create(payload)
                };

                var deleteResponse = await client.SendAsync(request, TestContext.Current.CancellationToken);
                var deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

                Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
                var deleteResult = JsonSerializer.Deserialize<List<DelegationDto>>(deleteResponsePayload);
                var deleteRow = Assert.Single(deleteResult);
                Assert.True(deleteRow.Changed);
            }

            // Both delegations were emptied, so no delegation to the agent remains.
            await Fixture.QueryDb(static async db =>
            {
                var delegations = await db.Delegations
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id && d.To.ToId == TestEntities.PersonPaula.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);

                Assert.Empty(delegations);
            });
        }
    }

    /// <summary>
    /// <see cref="ClientDelegationController.DeleteAgentAccessPackage(Guid, Guid, Guid, DelegationBatchInputDto, CancellationToken)"/>
    /// Removal of a delegation package whose stored RolePackageId points at a RolePackage row
    /// scoped to a different entity variant than the client.
    /// </summary>
    [IntegrationTest]
    public class DeleteAgentAccessPackagesWithStaleRolePackageId : IClassFixture<ApiFixture>
    {
        public DeleteAgentAccessPackagesWithStaleRolePackageId(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteAgentAccessPackagesWithStaleRolePackageId>(db =>
            {
                var businessManagerFromOkernToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationOkernBorettslag.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.BusinessManager,
                };

                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                var delegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = businessManagerFromOkernToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                // The client is a BRL unit, but the stored RolePackageId references the ESEK
                // scoped row. Rows with this shape exist in the database from before the
                // delegate path filtered RolePackage rows on the client's entity variant.
                var wrongVariantRolePackage = db.RolePackages.First(r =>
                    r.RoleId == RoleConstants.BusinessManager
                    && r.PackageId == PackageConstants.BusinessManagerRealEstate
                    && r.EntityVariantId == EntityVariantConstants.ESEK.Id);

                var delegationPackage = new DelegationPackage()
                {
                    DelegationId = delegationToPaula.Id,
                    PackageId = PackageConstants.BusinessManagerRealEstate.Id,
                    RolePackageId = wrongVariantRolePackage.Id,
                };

                db.Assignments.Add(businessManagerFromOkernToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Delegations.Add(delegationToPaula);
                db.DelegationPackages.Add(delegationPackage);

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
        public async Task DeleteAccessPackages_WithStoredWrongVariantRolePackageId_Returns200WithRemovedDelegation()
        {
            var client = CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Route}/agents/accesspackages/delete?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationOkernBorettslag}&agent={TestEntities.PersonPaula}")
            {
                Content = JsonContent.Create(new DelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.BusinessManager.Entity.Code,
                            Packages = [PackageConstants.BusinessManagerRealEstate.Entity.Urn]
                        }
                    ]
                })
            };

            var deleteResponse = await client.SendAsync(request, TestContext.Current.CancellationToken);
            var deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
            var deleteResult = JsonSerializer.Deserialize<List<DelegationDto>>(deleteResponsePayload);
            var deleteRow = Assert.Single(deleteResult);
            Assert.True(deleteRow.Changed);

            // The delegation package row is gone and the emptied delegation with it.
            await Fixture.QueryDb(static async db =>
            {
                var delegationPackages = await db.DelegationPackages
                    .Where(dp => dp.Delegation.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id && dp.Delegation.To.ToId == TestEntities.PersonPaula.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);

                var delegations = await db.Delegations
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id && d.To.ToId == TestEntities.PersonPaula.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);

                Assert.Empty(delegationPackages);
                Assert.Empty(delegations);
            });
        }
    }
    #endregion

    #region GET accessmanagement/api/v2/enduser/clientdelegations/agents/resources

    /// <summary>
    /// <see cref="ClientDelegationController.GetDelegatedResourcesToAgentsViaParty(Guid, Guid, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class GetDelegatedResourcesToAgents : IClassFixture<ApiFixture>
    {
        public GetDelegatedResourcesToAgents(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<GetDelegatedResourcesToAgents>(db =>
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

                var assignmentResourceAccountant = new AssignmentResource()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                var delegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var delegationResourceToPaula = new DelegationResource()
                {
                    DelegationId = delegationToPaula.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    AssignmentResourceId = assignmentResourceAccountant.Id,
                };

                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.AssignmentResources.Add(assignmentResourceAccountant);
                db.Delegations.Add(delegationToPaula);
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
                claims.Add(new Claim("scope", AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task ListDelegatedResourcesToAgent_ForAgentWithDelegatedResource_Returns200WithResourcesGroupedByClient()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/agents/resources?party={TestEntities.OrganizationVerdiqAS.Id}&agent={TestEntities.PersonPaula.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientResourcesDto>>(data);

            var nordisClient = Assert.Single(result.Items);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, nordisClient.Client.Id);

            var access = Assert.Single(nordisClient.Access);
            Assert.Equal(RoleConstants.Accountant.Id, access.Role.Id);

            var resource = Assert.Single(access.Resources);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, resource.Id);
            Assert.Equal(TestData.MattilsynetBakeryService.RefId, resource.RefId);
        }

        [Fact]
        public async Task ListDelegatedResourcesToAgent_ForAgentWithoutDelegatedResources_Returns200WithEmptyResult()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/agents/resources?party={TestEntities.OrganizationVerdiqAS.Id}&agent={TestEntities.PersonOrjan.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientResourcesDto>>(data);

            Assert.Empty(result.Items);
        }
    }
    #endregion

    #region GET accessmanagement/api/v2/enduser/clientdelegations/clients/resources

    /// <summary>
    /// <see cref="ClientDelegationController.GetDelegatedResourcesFromClientsViaParty(Guid, Guid, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class GetDelegatedResourcesFromClients : IClassFixture<ApiFixture>
    {
        public GetDelegatedResourcesFromClients(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<GetDelegatedResourcesFromClients>(db =>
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

                var assignmentResourceAccountant = new AssignmentResource()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                var delegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var delegationResourceToPaula = new DelegationResource()
                {
                    DelegationId = delegationToPaula.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    AssignmentResourceId = assignmentResourceAccountant.Id,
                };

                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.AssignmentResources.Add(assignmentResourceAccountant);
                db.Delegations.Add(delegationToPaula);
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
                claims.Add(new Claim("scope", AuthzConstants.SCOPE_ENDUSER_CLIENTDELEGATION_READ));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        [Fact]
        public async Task ListDelegatedResourcesFromClient_ForClientWithDelegatedResource_Returns200WithResourcesGroupedByAgent()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/clients/resources?party={TestEntities.OrganizationVerdiqAS.Id}&client={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var result = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.AgentResourcesDto>>(data);

            var paulaAgent = Assert.Single(result.Items);
            Assert.Equal(TestEntities.PersonPaula.Id, paulaAgent.Agent.Id);

            var access = Assert.Single(paulaAgent.Access);
            Assert.Equal(RoleConstants.Accountant.Id, access.Role.Id);

            var resource = Assert.Single(access.Resources);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, resource.Id);
            Assert.Equal(TestData.MattilsynetBakeryService.RefId, resource.RefId);
        }
    }
    #endregion

    #region POST accessmanagement/api/v2/enduser/clientdelegations/agents/resources

    /// <summary>
    /// <see cref="ClientDelegationController.DelegateResourceToAgent(Guid, Guid, Guid, ContractsV2.ResourceDelegationBatchInputDto, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DelegateResourceToAgent : IClassFixture<ApiFixture>
    {
        public DelegateResourceToAgent(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DelegateResourceToAgent>(db =>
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

                // The client Nordis delegated the bakery service to the facilitator Verdiq as a single resource.
                var assignmentResourceAccountant = new AssignmentResource()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Assignments.Add(agentFromVerdiqToOrjan);
                db.AssignmentResources.Add(assignmentResourceAccountant);

                // Verdiq also holds an accountant package from Nordis. Resources available through the
                // package have no AssignmentResource and are not delegable as single resources.
                db.AssignmentPackages.Add(new()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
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
        public async Task DelegateResource_WithSingleResourceAssignment_Returns200WithLinkedAssignmentResource()
        {
            var client = CreateClient();

            var delegationResult = await Delegate(client);

            var delegated = Assert.Single(delegationResult);
            Assert.True(delegated.Changed);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, delegated.ResourceId);
            Assert.Equal(TestEntities.OrganizationNordisAS.Id, delegated.FromId);
            Assert.Equal(TestEntities.PersonPaula.Id, delegated.ToId);
            Assert.Equal(TestEntities.OrganizationVerdiqAS.Id, delegated.ViaId);

            // Second delegation is a no-op.
            delegationResult = await Delegate(client);
            delegated = Assert.Single(delegationResult);
            Assert.False(delegated.Changed);

            // The delegated resource points at the originating assignment resource.
            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .Include(d => d.DelegationResources)
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id
                        && d.To.ToId == TestEntities.PersonPaula.Id
                        && d.From.FromId == TestEntities.OrganizationNordisAS.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.NotNull(delegation);
                var delegationResource = Assert.Single(delegation.DelegationResources);
                Assert.Equal(TestData.MattilsynetBakeryService.Id, delegationResource.ResourceId);

                var assignmentResource = await db.AssignmentResources
                    .FirstOrDefaultAsync(ar => ar.Id == delegationResource.AssignmentResourceId, TestContext.Current.CancellationToken);
                Assert.NotNull(assignmentResource);
                Assert.Equal(TestData.MattilsynetBakeryService.Id, assignmentResource.ResourceId);
            });

            // Read back from the client side.
            var getFromClient = await client.GetAsync($"{Route}/clients/resources?party={TestEntities.OrganizationVerdiqAS.Id}&client={TestEntities.OrganizationNordisAS.Id}", TestContext.Current.CancellationToken);
            var fromClientPayload = await getFromClient.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var fromClientResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.AgentResourcesDto>>(fromClientPayload);

            var paulaAccess = fromClientResult.Items.FirstOrDefault(p => p.Agent.Id == TestEntities.PersonPaula);
            Assert.NotNull(paulaAccess);
            var paulaResource = paulaAccess.Access.SelectMany(a => a.Resources).FirstOrDefault(r => r.Id == TestData.MattilsynetBakeryService.Id);
            Assert.NotNull(paulaResource);

            // Read back from the agent side.
            var getToAgent = await client.GetAsync($"{Route}/agents/resources?party={TestEntities.OrganizationVerdiqAS.Id}&agent={TestEntities.PersonPaula.Id}", TestContext.Current.CancellationToken);
            var toAgentPayload = await getToAgent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            var toAgentResult = JsonSerializer.Deserialize<PaginatedResult<ContractsV2.ClientResourcesDto>>(toAgentPayload);

            var nordisAccess = toAgentResult.Items.FirstOrDefault(p => p.Client.Id == TestEntities.OrganizationNordisAS);
            Assert.NotNull(nordisAccess);
            var nordisResource = nordisAccess.Access.SelectMany(a => a.Resources).FirstOrDefault(r => r.Id == TestData.MattilsynetBakeryService.Id);
            Assert.NotNull(nordisResource);

            static async Task<List<ContractsV2.ResourceDelegationDto>> Delegate(HttpClient client)
            {
                var response = await client.PostAsJsonAsync(
                    $"{Route}/agents/resources?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}",
                    new ContractsV2.ResourceDelegationBatchInputDto()
                    {
                        Values = [
                            new()
                            {
                                Role = RoleConstants.Accountant.Entity.Code,
                                Resources = [TestData.MattilsynetBakeryService.RefId]
                            }
                        ]
                    },
                    TestContext.Current.CancellationToken
                );

                var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);

                return JsonSerializer.Deserialize<List<ContractsV2.ResourceDelegationDto>>(data);
            }
        }

        [Fact]
        public async Task DelegateResource_WithResourceHeldThroughAccessPackageOnly_Returns400WithUserNotAuthorized()
        {
            var client = CreateClient();

            // Verdiq holds an accountant package from Nordis, but Sirius is not delegated to Verdiq as a
            // single resource. Package held access does not make a resource delegable onward.
            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/resources?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}",
                new ContractsV2.ResourceDelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Resources = [TestData.SiriusSkattemelding.RefId]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);
            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.UserNotAuthorized.ErrorCode, error.ErrorCode);
            });

            // Nothing was persisted.
            await Fixture.QueryDb(static async db =>
            {
                var delegationResources = await db.DelegationResources
                    .Where(r => r.ResourceId == TestData.SiriusSkattemelding.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);

                Assert.Empty(delegationResources);
            });
        }

        [Fact]
        public async Task DelegateResource_WithDuplicateResourceInPayload_Returns200WithSingleDelegationResource()
        {
            var client = CreateClient();

            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/resources?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonOrjan}",
                new ContractsV2.ResourceDelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Resources = [TestData.MattilsynetBakeryService.RefId, TestData.MattilsynetBakeryService.RefId]
                        },
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Resources = [TestData.MattilsynetBakeryService.RefId]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var result = JsonSerializer.Deserialize<List<ContractsV2.ResourceDelegationDto>>(data);
            Assert.Equal(3, result.Count);
            Assert.Single(result, r => r.Changed);

            // One delegation and one delegation resource row despite the repeated entries.
            await Fixture.QueryDb(static async db =>
            {
                var delegations = await db.Delegations
                    .Include(d => d.DelegationResources)
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id && d.To.ToId == TestEntities.PersonOrjan.Id)
                    .ToListAsync(TestContext.Current.CancellationToken);

                var delegation = Assert.Single(delegations);
                var delegationResource = Assert.Single(delegation.DelegationResources);
                Assert.Equal(TestData.MattilsynetBakeryService.Id, delegationResource.ResourceId);
            });
        }

        [Fact]
        public async Task DelegateResource_WithNonExistentResource_Returns400WithResourceNotExists()
        {
            var client = CreateClient();

            var response = await client.PostAsJsonAsync(
                $"{Route}/agents/resources?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={TestEntities.PersonPaula}",
                new ContractsV2.ResourceDelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Resources = ["unknown-resource-ref"]
                        }
                    ]
                },
                TestContext.Current.CancellationToken
            );

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);
            Assert.Single(problem.Errors);
            Assert.All(problem.Errors, error =>
            {
                Assert.Equal(ValidationErrors.ResourceNotExists.ErrorCode, error.ErrorCode);
            });
        }
    }

    #endregion

    #region POST accessmanagement/api/v2/enduser/clientdelegations/agents/resources/delete

    /// <summary>
    /// <see cref="ClientDelegationController.DeleteAgentResource(Guid, Guid, Guid, ContractsV2.ResourceDelegationBatchInputDto, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DeleteAgentResource : IClassFixture<ApiFixture>
    {
        public DeleteAgentResource(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteAgentResource>(db =>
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

                var assignmentResourceAccountant = new AssignmentResource()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                // Paula has only the resource delegated, so removing it must delete the delegation.
                var delegationToPaula = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var delegationResourceToPaula = new DelegationResource()
                {
                    DelegationId = delegationToPaula.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    AssignmentResourceId = assignmentResourceAccountant.Id,
                };

                // Orjan has both a package and the resource, so removing the resource keeps the delegation.
                var rolePackage = db.RolePackages.FirstOrDefault(r => r.RoleId == RoleConstants.Accountant && r.PackageId == PackageConstants.AccountantWithSigningRights);
                var delegationToOrjan = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToOrjan.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var delegationPackageToOrjan = new DelegationPackage()
                {
                    DelegationId = delegationToOrjan.Id,
                    RolePackageId = rolePackage.Id,
                    PackageId = PackageConstants.AccountantWithSigningRights,
                };

                var delegationResourceToOrjan = new DelegationResource()
                {
                    DelegationId = delegationToOrjan.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    AssignmentResourceId = assignmentResourceAccountant.Id,
                };

                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Assignments.Add(agentFromVerdiqToOrjan);
                db.AssignmentResources.Add(assignmentResourceAccountant);
                db.Delegations.Add(delegationToPaula);
                db.Delegations.Add(delegationToOrjan);
                db.DelegationResources.Add(delegationResourceToPaula);
                db.DelegationPackages.Add(delegationPackageToOrjan);
                db.DelegationResources.Add(delegationResourceToOrjan);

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
        public async Task DeleteResource_WhenLastAccessOnDelegation_Returns200WithRemovedDelegation()
        {
            var client = CreateClient();

            var deleteResult = await DeleteResource(client, TestEntities.PersonPaula.Id);

            var deleted = Assert.Single(deleteResult);
            Assert.True(deleted.Changed);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, deleted.ResourceId);

            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id && d.To.ToId == TestEntities.PersonPaula.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
                Assert.Null(delegation);

                var delegationResource = await db.DelegationResources
                    .Where(r => r.ResourceId == TestData.MattilsynetBakeryService.Id && r.Delegation.To.ToId == TestEntities.PersonPaula.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
                Assert.Null(delegationResource);
            });

            // Second removal is a no-op.
            deleteResult = await DeleteResource(client, TestEntities.PersonPaula.Id);
            deleted = Assert.Single(deleteResult);
            Assert.False(deleted.Changed);
        }

        [Fact]
        public async Task DeleteResource_WithRemainingPackage_Returns200WithKeptDelegation()
        {
            var client = CreateClient();

            var deleteResult = await DeleteResource(client, TestEntities.PersonOrjan.Id);

            var deleted = Assert.Single(deleteResult);
            Assert.True(deleted.Changed);

            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .Include(d => d.DelegationPackages)
                    .Include(d => d.DelegationResources)
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id && d.To.ToId == TestEntities.PersonOrjan.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.NotNull(delegation);
                Assert.Empty(delegation.DelegationResources);
                Assert.NotEmpty(delegation.DelegationPackages);
            });
        }

        private static async Task<List<ContractsV2.ResourceDelegationDto>> DeleteResource(HttpClient client, Guid agent)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Route}/agents/resources/delete?party={TestEntities.OrganizationVerdiqAS}&client={TestEntities.OrganizationNordisAS}&agent={agent}")
            {
                Content = JsonContent.Create(new ContractsV2.ResourceDelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Resources = [TestData.MattilsynetBakeryService.RefId],
                        }
                    ]
                })
            };

            var deleteResponse = await client.SendAsync(request, TestContext.Current.CancellationToken);
            var deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
            return JsonSerializer.Deserialize<List<ContractsV2.ResourceDelegationDto>>(deleteResponsePayload);
        }
    }
    #endregion

    #region POST accessmanagement/api/v2/enduser/clientdelegations/my/clients/resources/delete

    /// <summary>
    /// <see cref="ClientDelegationController.DeleteMyResourcesToClientViaProvider(Guid, Guid, ContractsV2.ResourceDelegationBatchInputDto, CancellationToken)"/>
    /// </summary>
    [IntegrationTest]
    public class DeleteMyClientResources : IClassFixture<ApiFixture>
    {
        public DeleteMyClientResources(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<DeleteMyClientResources>(db =>
            {
                // Paula is the agent on both delegations, since the endpoint always acts
                // on behalf of the authenticated user.
                var agentFromVerdiqToPaula = new Assignment()
                {
                    FromId = TestEntities.OrganizationVerdiqAS.Id,
                    ToId = TestEntities.PersonPaula,
                    RoleId = RoleConstants.Agent,
                };

                var accountantFromNordisToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationNordisAS.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };

                var accountantFromOkernToVerdiq = new Assignment()
                {
                    FromId = TestEntities.OrganizationOkernBorettslag.Id,
                    ToId = TestEntities.OrganizationVerdiqAS.Id,
                    RoleId = RoleConstants.Accountant,
                };

                var assignmentResourceNordis = new AssignmentResource()
                {
                    AssignmentId = accountantFromNordisToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                var assignmentResourceOkern = new AssignmentResource()
                {
                    AssignmentId = accountantFromOkernToVerdiq.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    PolicyPath = "mattilsynet-baker-konditorvare/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                };

                // From Nordis, Paula holds only the resource, so removing it deletes the delegation.
                var delegationFromNordis = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromNordisToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var delegationResourceFromNordis = new DelegationResource()
                {
                    DelegationId = delegationFromNordis.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    AssignmentResourceId = assignmentResourceNordis.Id,
                };

                // From Okern, Paula also holds a package, so removing the resource keeps the delegation.
                var rolePackage = db.RolePackages.FirstOrDefault(r => r.RoleId == RoleConstants.Accountant && r.PackageId == PackageConstants.AccountantWithSigningRights);
                var delegationFromOkern = new AccessMgmt.PersistenceEF.Models.Delegation()
                {
                    FromId = accountantFromOkernToVerdiq.Id,
                    ToId = agentFromVerdiqToPaula.Id,
                    FacilitatorId = TestEntities.OrganizationVerdiqAS.Id,
                };

                var delegationPackageFromOkern = new DelegationPackage()
                {
                    DelegationId = delegationFromOkern.Id,
                    RolePackageId = rolePackage.Id,
                    PackageId = PackageConstants.AccountantWithSigningRights,
                };

                var delegationResourceFromOkern = new DelegationResource()
                {
                    DelegationId = delegationFromOkern.Id,
                    ResourceId = TestData.MattilsynetBakeryService.Id,
                    AssignmentResourceId = assignmentResourceOkern.Id,
                };

                db.Assignments.Add(agentFromVerdiqToPaula);
                db.Assignments.Add(accountantFromNordisToVerdiq);
                db.Assignments.Add(accountantFromOkernToVerdiq);
                db.AssignmentResources.Add(assignmentResourceNordis);
                db.AssignmentResources.Add(assignmentResourceOkern);
                db.Delegations.Add(delegationFromNordis);
                db.Delegations.Add(delegationFromOkern);
                db.DelegationResources.Add(delegationResourceFromNordis);
                db.DelegationPackages.Add(delegationPackageFromOkern);
                db.DelegationResources.Add(delegationResourceFromOkern);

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
        public async Task DeleteMyClientResources_WhenLastAccessOnDelegation_Returns200WithRemovedDelegation()
        {
            var client = CreateClient();

            var deleteResult = await DeleteMyResource(client, TestEntities.OrganizationNordisAS.Id);

            var deleted = Assert.Single(deleteResult);
            Assert.True(deleted.Changed);
            Assert.Equal(TestData.MattilsynetBakeryService.Id, deleted.ResourceId);

            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id
                        && d.To.ToId == TestEntities.PersonPaula.Id
                        && d.From.FromId == TestEntities.OrganizationNordisAS.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
                Assert.Null(delegation);
            });

            // Second removal is a no-op.
            deleteResult = await DeleteMyResource(client, TestEntities.OrganizationNordisAS.Id);
            deleted = Assert.Single(deleteResult);
            Assert.False(deleted.Changed);
        }

        [Fact]
        public async Task DeleteMyClientResources_WithRemainingPackage_Returns200WithKeptDelegation()
        {
            var client = CreateClient();

            var deleteResult = await DeleteMyResource(client, TestEntities.OrganizationOkernBorettslag.Id);

            var deleted = Assert.Single(deleteResult);
            Assert.True(deleted.Changed);

            await Fixture.QueryDb(static async db =>
            {
                var delegation = await db.Delegations
                    .Include(d => d.DelegationPackages)
                    .Include(d => d.DelegationResources)
                    .Where(d => d.FacilitatorId == TestEntities.OrganizationVerdiqAS.Id
                        && d.To.ToId == TestEntities.PersonPaula.Id
                        && d.From.FromId == TestEntities.OrganizationOkernBorettslag.Id)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);

                Assert.NotNull(delegation);
                Assert.Empty(delegation.DelegationResources);
                Assert.NotEmpty(delegation.DelegationPackages);
            });
        }

        [Fact]
        public async Task DeleteMyClientResources_WithUnknownProviderAndClient_Returns400WithProviderAndClientQueryPointers()
        {
            var client = CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Route}/my/clients/resources/delete?provider={Guid.NewGuid()}&client={Guid.NewGuid()}")
            {
                Content = JsonContent.Create(new ContractsV2.ResourceDelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Resources = [TestData.MattilsynetBakeryService.RefId],
                        }
                    ]
                })
            };

            var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(data, SerializerOptions);

            Assert.Contains(problem.Errors, e => e.Paths.Contains("$QUERY/provider"));
            Assert.Single(problem.Errors, e => e.Paths.Contains("$QUERY/client"));
            Assert.DoesNotContain(problem.Errors, e => e.Paths.Contains("$QUERY/party") || e.Paths.Contains("$QUERY/from") || e.Paths.Contains("$QUERY/to") || e.Paths.Contains("$QUERY/agent"));
        }

        private static async Task<List<ContractsV2.ResourceDelegationDto>> DeleteMyResource(HttpClient client, Guid clientId)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Route}/my/clients/resources/delete?provider={TestEntities.OrganizationVerdiqAS}&client={clientId}")
            {
                Content = JsonContent.Create(new ContractsV2.ResourceDelegationBatchInputDto()
                {
                    Values = [
                        new()
                        {
                            Role = RoleConstants.Accountant.Entity.Code,
                            Resources = [TestData.MattilsynetBakeryService.RefId],
                        }
                    ]
                })
            };

            var deleteResponse = await client.SendAsync(request, TestContext.Current.CancellationToken);
            var deleteResponsePayload = await deleteResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
            return JsonSerializer.Deserialize<List<ContractsV2.ResourceDelegationDto>>(deleteResponsePayload);
        }
    }
    #endregion
}

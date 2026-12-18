using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Xml.Linq;
using Altinn.AccessManagement.Core.Clients.Interfaces;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessManagement.Core.Models.AccessList;
using Altinn.AccessManagement.Core.Repositories.Interfaces;
using Altinn.AccessManagement.Core.Services.Interfaces;
using Altinn.AccessManagement.TestUtils;
using Altinn.AccessManagement.TestUtils.Data;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessManagement.TestUtils.Mocks;
using Altinn.AccessMgmt.Core;
using Altinn.AccessMgmt.Core.Services.Contracts;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Altinn.Authorization.Api.Contracts.Authorization;
using Altinn.Authorization.Api.Contracts.Register;
using Altinn.Authorization.Api.Contracts.ResourceRegistry;
using Altinn.Authorization.Api.Contracts.ResourceRegistry.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Altinn.AccessManagement.ServiceOwner.Api.Tests.Integration.Controllers;

/// <summary>
/// Tests for the resource delegation endpoints in <see cref="ConnectionsController"/> in the ServiceOwner API.
/// </summary>
public partial class ServiceOwnerConnectionsControllerTest
{
    #region accessmanagement/api/v1/serviceowner/connections/resources

    /// <summary>
    /// Tests for <see cref="ConnectionsController.GetResourceRights(string, CancellationToken)"/>,
    /// <see cref="ConnectionsController.AddResource(ServiceOwnerResourceDelegation, CancellationToken)"/> and
    /// <see cref="ConnectionsController.RevokeResource(ServiceOwnerResourceDelegation, CancellationToken)"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Seed Data:
    /// - Provider "Skatteetaten" with the organization number of Stor og Mektig Tjenesteeier as RefId
    /// - Resource "Skattemelding" (app_skd_sirius-skattemelding-v1) moved to the Skatteetaten provider, so the
    ///   test service owner owns the resource
    /// - Provider "Testdepartementet" (ttd) without an organization number, owning the resource
    ///   ttd_inntektsopplysninger, like TTD in the test environments
    /// </para>
    /// <para>
    /// Mocks:
    /// - <see cref="ResourceRegistryClientMock"/> for the available right keys of the resource
    /// - <see cref="PolicyRetrievalPointWithWrittenPoliciesMock"/> for XACML policy lookups, including delegation policies written during the test
    /// - <see cref="PolicyFactoryMock"/> captures written XACML policies
    /// - <see cref="AccessListWithBakerJohnsenMock"/> for the access list of ttd_inntektsopplysninger, which is in access list mode
    /// </para>
    /// <para>
    /// Actors:
    /// - Stor og Mektig Tjenesteeier: the authenticated service owner, owner of the Skattemelding resource
    /// - Baker Johnsen: another organization, used as a service owner without ownership of the resource
    /// </para>
    /// </remarks>
    [IntegrationTest]
    public class AddRevokeResources : IClassFixture<ApiFixture>
    {
        private const string Resource = "app_skd_sirius-skattemelding-v1";

        private static readonly Guid SkatteetatenProviderId = Guid.Parse("0196b130-0000-7000-8000-000000000001");

        private const string MaskinportenSchemaResource = "skd_maskinporten_schema_test";

        private static readonly Guid MaskinportenSchemaResourceId = Guid.Parse("0196b130-0000-7000-8000-000000000003");

        private const string NonDelegableResource = "app_skd_taxreport";

        private static readonly Guid NonDelegableResourceId = Guid.Parse("0196b130-0000-7000-8000-000000000004");

        private const string TtdResource = "ttd_inntektsopplysninger";

        private static readonly Guid TtdProviderId = Guid.Parse("0196b130-0000-7000-8000-000000000005");

        private static readonly Guid TtdResourceId = Guid.Parse("0196b130-0000-7000-8000-000000000006");

        /// <summary>
        /// Not delegable locally and unknown to the resource registry mock, so only a local read of Delegable refuses it
        /// as not delegable; a registry lookup would answer InvalidResource.
        /// </summary>
        private const string LocalOnlyNonDelegableResource = "skd_local_only_not_delegable";

        private static readonly Guid LocalOnlyNonDelegableResourceId = Guid.Parse("0196b130-0000-7000-8000-000000000007");

        public AddRevokeResources(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableServiceOwnerResourceDelegation);
            Fixture.ConfigureServices(services =>
            {
                services.AddSingleton<IPolicyFactory, PolicyFactoryMock>();
                services.AddSingleton<IPolicyRetrievalPoint, PolicyRetrievalPointWithWrittenPoliciesMock>();
                services.AddSingleton<IAccessListsAuthorizationClient, AccessListWithBakerJohnsenMock>();
            });

            Fixture.EnsureSeedOnce<AddRevokeResources>(db =>
            {
                db.Providers.Add(new Provider()
                {
                    Id = SkatteetatenProviderId,
                    Name = "Skatteetaten",
                    Code = "skd",
                    RefId = TestData.StorMektigTenesteeier.Entity.OrganizationIdentifier,
                    TypeId = ProviderTypeConstants.ServiceOwner,
                });
                db.SaveChanges();

                Resource resource = db.Resources.Single(r => r.Id == TestData.SiriusSkattemelding.Id);
                resource.ProviderId = SkatteetatenProviderId;
                db.SaveChanges();

                db.Resources.Add(new Resource()
                {
                    Id = NonDelegableResourceId,
                    Name = "Skattemelding uten delegeringsadgang",
                    Description = "Resource owned by the test service owner with delegable false in the resource registry",
                    RefId = NonDelegableResource,
                    TypeId = resource.TypeId,
                    ProviderId = SkatteetatenProviderId,
                    Delegable = false,
                });
                db.Resources.Add(new Resource()
                {
                    Id = LocalOnlyNonDelegableResourceId,
                    Name = "Lokal ressurs uten delegeringsadgang",
                    Description = "Resource owned by the test service owner, not delegable and unknown to the resource registry mock",
                    RefId = LocalOnlyNonDelegableResource,
                    TypeId = resource.TypeId,
                    ProviderId = SkatteetatenProviderId,
                    Delegable = false,
                });
                db.SaveChanges();

                Guid maskinportenSchemaTypeId = db.ResourceTypes.Single(t => t.Name == "MaskinportenSchema").Id;
                db.Resources.Add(new Resource()
                {
                    Id = MaskinportenSchemaResourceId,
                    Name = "Maskinporten schema owned by the test service owner",
                    Description = "Maskinporten schema owned by the test service owner",
                    RefId = MaskinportenSchemaResource,
                    TypeId = maskinportenSchemaTypeId,
                    ProviderId = SkatteetatenProviderId,
                });
                db.SaveChanges();

                db.Providers.Add(new Provider()
                {
                    Id = TtdProviderId,
                    Name = "Testdepartementet",
                    Code = "ttd",
                    RefId = string.Empty,
                    TypeId = ProviderTypeConstants.ServiceOwner,
                });
                db.Resources.Add(new Resource()
                {
                    Id = TtdResourceId,
                    Name = "Inntektsopplysninger",
                    Description = "Resource owned by a service owner without an organization number",
                    RefId = TtdResource,
                    TypeId = resource.TypeId,
                    ProviderId = TtdProviderId,
                    AccessListMode = ResourceAccessListMode.Enabled,
                });
                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient(string orgNumber = null, string scope = AuthzConstants.SCOPE_SERVICEOWNER_RESOURCE_DELEGATION_WRITE, string orgCode = "SKD")
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                if (orgCode is not null)
                {
                    claims.Add(new Claim(AltinnCoreClaimTypes.Org, orgCode));
                }

                claims.Add(new Claim("scope", scope));
                claims.Add(new Claim("consumer", GetConsumerClaimJson(orgNumber ?? TestData.StorMektigTenesteeier.Entity.OrganizationIdentifier)));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        private static string GetConsumerClaimJson(string orgNumber)
        {
            return $$"""{ "authority":"iso6523-actorid-upis", "ID":"0192:{{orgNumber}}"}""";
        }

        private static ServiceOwnerResourceDelegation CreateRequest(ServiceOwnerConnectionPartyUrn from, ServiceOwnerConnectionPartyUrn to, IEnumerable<string> rightKeys = null, string resource = Resource)
        {
            return new ServiceOwnerResourceDelegation()
            {
                From = from,
                To = to,
                Resource = resource,
                RightKeys = rightKeys is null ? null : new RightKeyListDto { DirectRightKeys = rightKeys },
            };
        }

        private static ServiceOwnerConnectionPartyUrn Person(ConstantDefinition<Entity> entity)
        {
            return ServiceOwnerConnectionPartyUrn.PersonId.Create(PersonIdentifier.Parse(entity.Entity.PersonIdentifier));
        }

        private static ServiceOwnerConnectionPartyUrn Organization(ConstantDefinition<Entity> entity)
        {
            return ServiceOwnerConnectionPartyUrn.OrganizationId.Create(OrganizationNumber.Parse(entity.Entity.OrganizationIdentifier));
        }

        /// <summary>
        /// Gets the available right keys for the resource through the rights endpoint.
        /// </summary>
        private async Task<List<string>> GetAvailableRightKeys(string resource = Resource, string orgCode = "SKD")
        {
            var client = CreateClient(orgCode: orgCode);
            var response = await client.GetAsync($"{Route}/resources/rights?resource={resource}", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var rights = await response.Content.ReadFromJsonAsync<List<RightDto>>(TestContext.Current.CancellationToken);
            Assert.NotNull(rights);
            Assert.NotEmpty(rights);

            return rights.Select(r => r.Key).ToList();
        }

        /// <summary>
        /// Delegates all available right keys on the resource from one party to another as the test service owner.
        /// </summary>
        private async Task<ServiceOwnerResourceDelegation> AddResource(ServiceOwnerConnectionPartyUrn from, ServiceOwnerConnectionPartyUrn to, string resource = Resource, string orgCode = "SKD")
        {
            var request = CreateRequest(from, to, await GetAvailableRightKeys(resource, orgCode), resource);
            var response = await CreateClient(orgCode: orgCode).PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Response body: {content}");

            return request;
        }

        private async Task<AssignmentResource> GetAssignmentResource(Guid fromId, Guid toId, Guid? resourceId = null)
        {
            Guid expectedResourceId = resourceId ?? TestData.SiriusSkattemelding.Id;
            AssignmentResource assignmentResource = null;
            await Fixture.QueryDb(async db =>
            {
                assignmentResource = await db.AssignmentResources
                    .Include(ar => ar.Assignment)
                    .Where(ar => ar.Assignment.FromId == fromId)
                    .Where(ar => ar.Assignment.ToId == toId)
                    .Where(ar => ar.Assignment.RoleId == RoleConstants.Rightholder)
                    .Where(ar => ar.ResourceId == expectedResourceId)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
            });

            return assignmentResource;
        }

        private async Task<Assignment> GetRightholderAssignment(Guid fromId, Guid toId)
        {
            Assignment assignment = null;
            await Fixture.QueryDb(async db =>
            {
                assignment = await db.Assignments
                    .Where(a => a.FromId == fromId)
                    .Where(a => a.ToId == toId)
                    .Where(a => a.RoleId == RoleConstants.Rightholder)
                    .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
            });

            return assignment;
        }

        private static async Task AssertProblemCode(HttpResponseMessage response, string expectedCode, string expectedDetail = null)
        {
            var problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
            Assert.NotNull(problemDetails);
            Assert.Equal(expectedCode, problemDetails.Extensions["code"].ToString());
            if (expectedDetail is not null)
            {
                Assert.Equal(expectedDetail, problemDetails.Detail);
            }
        }

        /// <summary>
        /// Counts the rules in the delegation policy written to the given path. The XACML parser refuses a policy
        /// without rules, so the rules are counted from the XML directly.
        /// </summary>
        private int GetWrittenPolicyRuleCount(string policyPath)
        {
            var policyFactory = Fixture.Server.Services.GetRequiredService<IPolicyFactory>() as PolicyFactoryMock;
            Assert.NotNull(policyFactory);
            Assert.True(policyFactory.WrittenPolicies.TryGetValue(policyPath, out byte[] content), $"No policy written at {policyPath}");

            XDocument policy = XDocument.Load(new MemoryStream(content));
            return policy.Descendants().Count(element => element.Name.LocalName == "Rule");
        }

        /// <summary>
        /// The service owner owning the resource gets the right keys defined in the resource policy.
        /// </summary>
        [Fact]
        public async Task GetResourceRights_AsResourceOwner_Returns200WithRightKeys()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/resources/rights?resource={Resource}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var rights = await response.Content.ReadFromJsonAsync<List<RightDto>>(TestContext.Current.CancellationToken);
            Assert.NotNull(rights);
            Assert.NotEmpty(rights);
            Assert.All(rights, right => Assert.False(string.IsNullOrEmpty(right.Key)));
        }

        /// <summary>
        /// A service owner that does not own the resource is denied. The org claim matches the provider code, but it
        /// is only consulted for a provider without an organization number.
        /// </summary>
        [Fact]
        public async Task GetResourceRights_AsOtherServiceOwner_Returns403ResourceDelegationNotAuthorized()
        {
            var client = CreateClient(TestData.BakerJohnsen.Entity.OrganizationIdentifier);

            var response = await client.GetAsync($"{Route}/resources/rights?resource={Resource}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            await AssertProblemCode(response, "AM-00048");
        }

        /// <summary>
        /// An unknown resource identifier gives an invalid resource problem.
        /// </summary>
        [Fact]
        public async Task GetResourceRights_WithUnknownResource_Returns400InvalidResource()
        {
            var client = CreateClient();

            var response = await client.GetAsync($"{Route}/resources/rights?resource=nonexistent_resource", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00027");
        }

        /// <summary>
        /// The service owner delegates the resource between two organizations. The rightholder assignment is created,
        /// the assignment resource is stored with the service owner as the one who changed it, and a delegation policy is written.
        /// </summary>
        [Fact]
        public async Task AddResource_BetweenOrganizations_Returns200AndCreatesAssignmentResource()
        {
            List<string> rightKeys = await GetAvailableRightKeys();
            var request = CreateRequest(Organization(TestData.FredriksonsFabrikk), Organization(TestData.RegnskapNorge), rightKeys);

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Response body: {content}");

            var result = await response.Content.ReadFromJsonAsync<AssignmentResourceDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(result);
            Assert.Equal(TestData.SiriusSkattemelding.Id, result.ResourceId);

            Assignment assignment = await GetRightholderAssignment(TestData.FredriksonsFabrikk.Id, TestData.RegnskapNorge.Id);
            Assert.NotNull(assignment);
            Assert.Equal(TestData.StorMektigTenesteeier.Id, assignment.Audit_ChangedBy);

            AssignmentResource assignmentResource = await GetAssignmentResource(TestData.FredriksonsFabrikk.Id, TestData.RegnskapNorge.Id);
            Assert.NotNull(assignmentResource);
            Assert.Equal(result.Id, assignmentResource.Id);
            Assert.Equal(assignment.Id, assignmentResource.AssignmentId);
            Assert.Equal(TestData.StorMektigTenesteeier.Id, assignmentResource.Audit_ChangedBy);

            Assert.Equal(rightKeys.Count, GetWrittenPolicyRuleCount(assignmentResource.PolicyPath));
        }

        /// <summary>
        /// The service owner delegates the resource between two persons.
        /// </summary>
        [Fact]
        public async Task AddResource_BetweenPersons_Returns200AndCreatesAssignmentResource()
        {
            var request = CreateRequest(Person(TestData.VegardSolberg), Person(TestData.IngerNygard), await GetAvailableRightKeys());

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Response body: {content}");

            AssignmentResource assignmentResource = await GetAssignmentResource(TestData.VegardSolberg.Id, TestData.IngerNygard.Id);
            Assert.NotNull(assignmentResource);
        }

        /// <summary>
        /// The service owner cannot add to a resource delegation that someone else changed last. The
        /// decision the party made itself takes priority over the service owner.
        /// </summary>
        [Fact]
        public async Task AddResource_WhereResourceWasDelegatedByOthers_Returns400ResourceDelegationChangedByOther()
        {
            await Fixture.QueryDb(async db =>
            {
                var assignment = new Assignment()
                {
                    FromId = TestData.AstridJohansen.Id,
                    ToId = TestData.TrondLarsen.Id,
                    RoleId = RoleConstants.Rightholder,
                };
                db.Assignments.Add(assignment);
                db.AssignmentResources.Add(new AssignmentResource()
                {
                    AssignmentId = assignment.Id,
                    ResourceId = TestData.SiriusSkattemelding.Id,
                    PolicyPath = "skd/sirius-skattemelding-v1/50200014/p50200015/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                });
                await db.SaveChangesAsync(new AuditValues(TestData.BakerJohnsen.Id), TestContext.Current.CancellationToken);
            });

            var request = CreateRequest(Person(TestData.AstridJohansen), Person(TestData.TrondLarsen), await GetAvailableRightKeys());

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00050");
        }

        /// <summary>
        /// The service owner can still add to a resource delegation it wrote itself.
        /// </summary>
        [Fact]
        public async Task AddResource_WhereResourceWasDelegatedByTheSameServiceOwner_Returns200()
        {
            await AddResource(Person(TestData.BjornMoe), Person(TestData.HelgeNilsen));

            var request = CreateRequest(Person(TestData.BjornMoe), Person(TestData.HelgeNilsen), await GetAvailableRightKeys());

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Response body: {content}");
            Assert.NotNull(await GetAssignmentResource(TestData.BjornMoe.Id, TestData.HelgeNilsen.Id));
        }

        /// <summary>
        /// Right keys must be given explicitly in the delegation body.
        /// </summary>
        [Fact]
        public async Task AddResource_WithoutRightKeys_Returns400MissingRightKey()
        {
            var request = CreateRequest(Organization(TestData.FredriksonsFabrikk), Organization(TestData.SvendsenAutomobil));

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00033");
            Assert.Null(await GetRightholderAssignment(TestData.FredriksonsFabrikk.Id, TestData.SvendsenAutomobil.Id));
        }

        /// <summary>
        /// A right key that is not in the resource policy is rejected before anything is written.
        /// </summary>
        [Fact]
        public async Task AddResource_WithUnknownRightKey_Returns400InvalidRightKey()
        {
            var request = CreateRequest(Organization(TestData.FredriksonsFabrikk), Organization(TestData.SvendsenAutomobil), ["some-fake-right-key"]);

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00036");
            Assert.Null(await GetRightholderAssignment(TestData.FredriksonsFabrikk.Id, TestData.SvendsenAutomobil.Id));
        }

        /// <summary>
        /// A service owner that does not own the resource cannot delegate it, and is told who owns it and which
        /// organization its token is for.
        /// </summary>
        [Fact]
        public async Task AddResource_AsOtherServiceOwner_Returns403ResourceDelegationNotAuthorized()
        {
            var request = CreateRequest(Organization(TestData.FredriksonsFabrikk), Organization(TestData.SvendsenAutomobil), await GetAvailableRightKeys());

            var response = await CreateClient(TestData.BakerJohnsen.Entity.OrganizationIdentifier, orgCode: null).PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            await AssertProblemCode(
                response,
                "AM-00048",
                $"Resource '{Resource}' is owned by skd ({TestData.StorMektigTenesteeier.Entity.OrganizationIdentifier}), but the token is for {TestData.BakerJohnsen.Entity.OrganizationIdentifier}");
        }

        /// <summary>
        /// Every endpoint checks the resource type before ownership: a MaskinportenSchema resource cannot be
        /// delegated here whoever asks, so a service owner that does not own it gets that answer rather than 403.
        /// </summary>
        [Theory]
        [InlineData("resources/rights")]
        [InlineData("resources")]
        [InlineData("resources/revoke")]
        public async Task AnyEndpoint_ForMaskinportenSchemaResource_AsOtherServiceOwner_Returns400ResourceNotDelegable(string endpoint)
        {
            var client = CreateClient(TestData.BakerJohnsen.Entity.OrganizationIdentifier);

            var response = endpoint == "resources/rights"
                ? await client.GetAsync($"{Route}/{endpoint}?resource={MaskinportenSchemaResource}", TestContext.Current.CancellationToken)
                : await client.PostAsJsonAsync($"{Route}/{endpoint}", CreateMaskinportenSchemaRequest(), TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(
                response,
                "AM-00042",
                $"Resource '{MaskinportenSchemaResource}' is of type MaskinportenSchema, which cannot be delegated through this API");
        }

        /// <summary>
        /// The rights lookup and the add endpoint check the Delegable flag before ownership, so a
        /// service owner that does not own a non-delegable resource gets that answer rather than 403.
        /// </summary>
        [Theory]
        [InlineData("resources/rights")]
        [InlineData("resources")]
        public async Task RightsAndAdd_ForNonDelegableResource_AsOtherServiceOwner_Returns400ResourceNotDelegable(string endpoint)
        {
            var client = CreateClient(TestData.BakerJohnsen.Entity.OrganizationIdentifier);

            var response = endpoint == "resources/rights"
                ? await client.GetAsync($"{Route}/{endpoint}?resource={NonDelegableResource}", TestContext.Current.CancellationToken)
                : await client.PostAsJsonAsync($"{Route}/{endpoint}", CreateRequest(Organization(TestData.FredriksonsFabrikk), Organization(TestData.RegnskapNorge), ["read"], NonDelegableResource), TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(
                response,
                "AM-00042",
                $"Resource '{NonDelegableResource}' is marked as not delegable in the Resource Registry");
        }

        /// <summary>
        /// The Delegable flag is read from the local resource, so a resource the resource registry does not know is
        /// still refused when it is not delegable locally, and before ownership.
        /// </summary>
        [Theory]
        [InlineData("resources/rights")]
        [InlineData("resources")]
        public async Task RightsAndAdd_ForLocallyNonDelegableResource_AsOtherServiceOwner_Returns400ResourceNotDelegable(string endpoint)
        {
            var client = CreateClient(TestData.BakerJohnsen.Entity.OrganizationIdentifier);

            var response = endpoint == "resources/rights"
                ? await client.GetAsync($"{Route}/{endpoint}?resource={LocalOnlyNonDelegableResource}", TestContext.Current.CancellationToken)
                : await client.PostAsJsonAsync($"{Route}/{endpoint}", CreateRequest(Organization(TestData.FredriksonsFabrikk), Organization(TestData.RegnskapNorge), ["read"], LocalOnlyNonDelegableResource), TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(
                response,
                "AM-00042",
                $"Resource '{LocalOnlyNonDelegableResource}' is marked as not delegable in the Resource Registry");
        }

        /// <summary>
        /// Parties must be given as a person identifier or an organization identifier of an existing party.
        /// </summary>
        [Fact]
        public async Task AddResource_WithUnknownParty_Returns400ConnectionEntitiesDoNotExist()
        {
            var request = CreateRequest(Organization(TestData.FredriksonsFabrikk), ServiceOwnerConnectionPartyUrn.PartyUuid.Create(Guid.NewGuid()), await GetAvailableRightKeys());

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00021");
        }

        /// <summary>
        /// A party cannot delegate to itself.
        /// </summary>
        [Fact]
        public async Task AddResource_ToSameParty_Returns400SelfDelegationNotAllowed()
        {
            var request = CreateRequest(Organization(TestData.FredriksonsFabrikk), Organization(TestData.FredriksonsFabrikk), await GetAvailableRightKeys());

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00053");
        }

        [Fact]
        public async Task AddResource_WithoutAuthentication_Returns401()
        {
            var request = CreateRequest(Organization(TestData.FredriksonsFabrikk), Organization(TestData.SvendsenAutomobil), ["read"]);

            var response = await Fixture.Server.CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        /// <summary>
        /// The package delegation scope does not give access to the resource delegation endpoints.
        /// </summary>
        [Fact]
        public async Task AddResource_WithPackageDelegationScope_Returns403()
        {
            var request = CreateRequest(Organization(TestData.FredriksonsFabrikk), Organization(TestData.SvendsenAutomobil), ["read"]);

            var response = await CreateClient(scope: AuthzConstants.SCOPE_SERVICEOWNER_PACKAGE_DELEGATION_WRITE).PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        /// <summary>
        /// Revoking the only access on an assignment created by the service owner removes the assignment resource,
        /// clears the delegation policy and removes the assignment.
        /// </summary>
        [Fact]
        public async Task RevokeResource_WhereAssignmentWasCreatedByServiceOwner_Returns204AndRemovesAssignment()
        {
            var request = await AddResource(Person(TestData.SiljeHaugen), Person(TestData.EinarBerg));
            AssignmentResource assignmentResource = await GetAssignmentResource(TestData.SiljeHaugen.Id, TestData.EinarBerg.Id);
            Assert.NotNull(assignmentResource);

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.NoContent, $"Expected NoContent but got {response.StatusCode}. Response body: {content}");

            Assert.Null(await GetAssignmentResource(TestData.SiljeHaugen.Id, TestData.EinarBerg.Id));
            Assert.Null(await GetRightholderAssignment(TestData.SiljeHaugen.Id, TestData.EinarBerg.Id));

            Assert.Equal(0, GetWrittenPolicyRuleCount(assignmentResource.PolicyPath));
        }

        /// <summary>
        /// Revoking the resource keeps the assignment when the assignment still carries other access.
        /// </summary>
        [Fact]
        public async Task RevokeResource_WhereAssignmentHasOtherAccess_Returns204AndKeepsAssignment()
        {
            var request = await AddResource(Person(TestData.ToneKvam), Person(TestData.ArneLund));
            Assignment assignment = await GetRightholderAssignment(TestData.ToneKvam.Id, TestData.ArneLund.Id);
            Assert.NotNull(assignment);

            await Fixture.QueryDb(async db =>
            {
                db.AssignmentPackages.Add(new AssignmentPackage()
                {
                    AssignmentId = assignment.Id,
                    PackageId = PackageConstants.InnbyggerSkatteforholdPrivatpersoner.Id,
                });
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Null(await GetAssignmentResource(TestData.ToneKvam.Id, TestData.ArneLund.Id));
            Assert.NotNull(await GetRightholderAssignment(TestData.ToneKvam.Id, TestData.ArneLund.Id));
        }

        /// <summary>
        /// Revoking the resource keeps the assignment when the assignment was not created by the service owner,
        /// even if the resource was the only access on it.
        /// </summary>
        [Fact]
        public async Task RevokeResource_WhereAssignmentWasCreatedByOthers_Returns204AndKeepsAssignment()
        {
            await Fixture.QueryDb(async db =>
            {
                db.Assignments.Add(new Assignment()
                {
                    FromId = TestData.GeirPedersen.Id,
                    ToId = TestData.MaritEriksen.Id,
                    RoleId = RoleConstants.Rightholder,
                });
                await db.SaveChangesAsync(new AuditValues(TestData.BakerJohnsen.Id), TestContext.Current.CancellationToken);
            });

            var request = await AddResource(Person(TestData.GeirPedersen), Person(TestData.MaritEriksen));
            Assert.NotNull(await GetAssignmentResource(TestData.GeirPedersen.Id, TestData.MaritEriksen.Id));

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Null(await GetAssignmentResource(TestData.GeirPedersen.Id, TestData.MaritEriksen.Id));
            Assert.NotNull(await GetRightholderAssignment(TestData.GeirPedersen.Id, TestData.MaritEriksen.Id));
        }

        /// <summary>
        /// The service owner can only revoke resource delegations it made itself.
        /// </summary>
        [Fact]
        public async Task RevokeResource_WhereResourceWasNotDelegatedByServiceOwner_Returns400ResourceNotRevocableFromAssignment()
        {
            await Fixture.QueryDb(async db =>
            {
                var assignment = new Assignment()
                {
                    FromId = TestData.RandiLie.Id,
                    ToId = TestData.KnutVik.Id,
                    RoleId = RoleConstants.Rightholder,
                };
                db.Assignments.Add(assignment);
                db.AssignmentResources.Add(new AssignmentResource()
                {
                    AssignmentId = assignment.Id,
                    ResourceId = TestData.SiriusSkattemelding.Id,
                    PolicyPath = "skd/sirius-skattemelding-v1/50200011/p50200003/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                });
                await db.SaveChangesAsync(new AuditValues(TestData.BakerJohnsen.Id), TestContext.Current.CancellationToken);
            });

            var request = CreateRequest(Person(TestData.RandiLie), Person(TestData.KnutVik));

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00049");
            Assert.NotNull(await GetAssignmentResource(TestData.RandiLie.Id, TestData.KnutVik.Id));
        }

        /// <summary>
        /// Revoke does not check the resource registry's Delegable flag, so the service owner can still revoke a
        /// delegation of a resource that has since been marked as not delegable.
        /// </summary>
        [Fact]
        public async Task RevokeResource_ForNonDelegableResource_DelegatedByServiceOwner_Returns204AndRemovesAssignmentResource()
        {
            await Fixture.QueryDb(async db =>
            {
                var assignment = new Assignment()
                {
                    FromId = TestData.BodilFarmor.Id,
                    ToId = TestData.Milena.Id,
                    RoleId = RoleConstants.Rightholder,
                };
                db.Assignments.Add(assignment);
                db.AssignmentResources.Add(new AssignmentResource()
                {
                    AssignmentId = assignment.Id,
                    ResourceId = NonDelegableResourceId,
                    PolicyPath = "skd/taxreport/delegationpolicy.xml",
                    PolicyVersion = "1.0",
                });
                await db.SaveChangesAsync(new AuditValues(TestData.StorMektigTenesteeier.Id), TestContext.Current.CancellationToken);
            });

            var request = CreateRequest(Person(TestData.BodilFarmor), Person(TestData.Milena), resource: NonDelegableResource);

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.NoContent, $"Expected NoContent but got {response.StatusCode}. Response body: {content}");
            Assert.Null(await GetAssignmentResource(TestData.BodilFarmor.Id, TestData.Milena.Id, NonDelegableResourceId));
        }

        /// <summary>
        /// Revoking a delegation that does not exist is a no-op.
        /// </summary>
        [Fact]
        public async Task RevokeResource_WhereAssignmentDoesNotExist_Returns204NoContent()
        {
            var request = CreateRequest(Person(TestData.OddHalvorsen), Person(TestData.LivKristiansen));

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// A service owner that does not own the resource cannot revoke delegations of it.
        /// </summary>
        [Fact]
        public async Task RevokeResource_AsOtherServiceOwner_Returns403ResourceDelegationNotAuthorized()
        {
            var request = CreateRequest(Person(TestData.OddHalvorsen), Person(TestData.LivKristiansen));

            var response = await CreateClient(TestData.BakerJohnsen.Entity.OrganizationIdentifier).PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            await AssertProblemCode(response, "AM-00048");
        }

        /// <summary>
        /// Revoking the resource removes the rightholder assignment even while the same two parties still have an
        /// Altinn 2 role assignment between them. Altinn 2 roles only hold the assignment back when the removal
        /// cascades, and a revoke made by a service owner never cascades.
        /// </summary>
        [Fact]
        public async Task RevokeResource_WhereAltinn2RoleAssignmentExists_Returns204AndRemovesAssignment()
        {
            var request = await AddResource(Organization(TestData.DumboAdventures), Organization(TestData.MittRegnskap));
            Assert.NotNull(await GetRightholderAssignment(TestData.DumboAdventures.Id, TestData.MittRegnskap.Id));

            await Fixture.QueryDb(async db =>
            {
                db.Assignments.Add(new Assignment()
                {
                    FromId = TestData.DumboAdventures.Id,
                    ToId = TestData.MittRegnskap.Id,
                    RoleId = RoleConstants.PrimaryIndustryAndFoodstuff,
                });
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Null(await GetAssignmentResource(TestData.DumboAdventures.Id, TestData.MittRegnskap.Id));
            Assert.Null(await GetRightholderAssignment(TestData.DumboAdventures.Id, TestData.MittRegnskap.Id));
        }

        /// <summary>
        /// MaskinportenSchema resources are delegated through the dedicated Maskinporten delegation API, so the
        /// rights endpoint refuses them even when the service owner owns the resource.
        /// </summary>
        [Fact]
        public async Task GetResourceRights_ForMaskinportenSchemaResource_Returns400ResourceNotDelegable()
        {
            var response = await CreateClient().GetAsync($"{Route}/resources/rights?resource={MaskinportenSchemaResource}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00042");
        }

        /// <summary>
        /// A resource the service owner owns, but which is marked as not delegable, is refused by
        /// the rights lookup as well, so it does not advertise rights that the add endpoint refuses to delegate.
        /// </summary>
        [Fact]
        public async Task GetResourceRights_ForNonDelegableResource_Returns400ResourceNotDelegable()
        {
            var response = await CreateClient().GetAsync($"{Route}/resources/rights?resource={NonDelegableResource}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00042");
        }

        /// <summary>
        /// A resource the service owner owns, but which is not delegable, is refused before anything is written.
        /// </summary>
        [Fact]
        public async Task AddResource_ForNonDelegableResource_Returns400ResourceNotDelegable()
        {
            var request = CreateRequest(Organization(TestData.FredriksonsFabrikk), Organization(TestData.SvendsenAutomobil), ["some-right-key"], NonDelegableResource);

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00042");
            Assert.Null(await GetRightholderAssignment(TestData.FredriksonsFabrikk.Id, TestData.SvendsenAutomobil.Id));
        }

        /// <summary>
        /// Calls the service directly, so the controller's own check of the local resource's Delegable value does not answer first:
        /// the service refuses the resource because the local resource is not delegable.
        /// </summary>
        [Fact]
        public async Task Service_GetResourceRights_ForNonDelegableLocalResource_ReturnsResourceNotDelegable()
        {
            using var scope = Fixture.Server.Services.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IServiceOwnerConnectionService>();

            var result = await service.GetResourceRights(LocalOnlyNonDelegableResource, cancellationToken: TestContext.Current.CancellationToken);

            Assert.True(result.IsProblem);
            Assert.Equal(Problems.ResourceNotDelegable.ErrorCode, result.Problem.ErrorCode);
        }

        /// <summary>
        /// Calls the service directly, so the controller's own check of the local resource's Delegable value does not answer first:
        /// the service refuses the resource because the local resource is not delegable, before anything is written.
        /// </summary>
        [Fact]
        public async Task Service_AddResource_ForNonDelegableLocalResource_ReturnsResourceNotDelegable()
        {
            using var scope = Fixture.Server.Services.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IServiceOwnerConnectionService>();

            Resource resource = null;
            await Fixture.QueryDb(async db =>
            {
                resource = await db.Resources.AsNoTracking().Include(r => r.Type).SingleAsync(r => r.Id == LocalOnlyNonDelegableResourceId, TestContext.Current.CancellationToken);
            });

            var result = await service.AddResource(
                TestData.FredriksonsFabrikk.Id,
                TestData.SvendsenAutomobil.Id,
                resource,
                ["some-right-key"],
                TestData.StorMektigTenesteeier.Id,
                options =>
                {
                    options.AllowedWriteFromEntityTypes = [EntityTypeConstants.Organization, EntityTypeConstants.Person];
                    options.AllowedWriteToEntityTypes = [EntityTypeConstants.Organization, EntityTypeConstants.Person];
                },
                TestContext.Current.CancellationToken);

            Assert.True(result.IsProblem);
            Assert.Equal(Problems.ResourceNotDelegable.ErrorCode, result.Problem.ErrorCode);
            Assert.Null(await GetRightholderAssignment(TestData.FredriksonsFabrikk.Id, TestData.SvendsenAutomobil.Id));
        }

        /// <summary>
        /// A MaskinportenSchema resource cannot be delegated as a rightholder resource.
        /// </summary>
        [Fact]
        public async Task AddResource_ForMaskinportenSchemaResource_Returns400ResourceNotDelegable()
        {
            var request = CreateMaskinportenSchemaRequest();

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00042");
        }

        /// <summary>
        /// A MaskinportenSchema resource cannot be revoked as a rightholder resource either.
        /// </summary>
        [Fact]
        public async Task RevokeResource_ForMaskinportenSchemaResource_Returns400ResourceNotDelegable()
        {
            var request = CreateMaskinportenSchemaRequest();

            var response = await CreateClient().PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00042");
        }

        /// <summary>
        /// A service owner without an organization number, like TTD in the test environments, owns a resource when
        /// the org claim of the token equals the provider code.
        /// </summary>
        [Fact]
        public async Task GetResourceRights_AsProviderWithoutOrganizationNumber_WithMatchingOrgClaim_Returns200WithRightKeys()
        {
            var client = CreateClient(orgCode: "ttd");

            var response = await client.GetAsync($"{Route}/resources/rights?resource={TtdResource}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var rights = await response.Content.ReadFromJsonAsync<List<RightDto>>(TestContext.Current.CancellationToken);
            Assert.NotNull(rights);
            Assert.NotEmpty(rights);
        }

        /// <summary>
        /// A provider without an organization number is never matched on the consumer organization number, so a token
        /// with another org claim, or without one, is denied even when the consumer is a service owner.
        /// </summary>
        [Theory]
        [InlineData("SKD")]
        [InlineData(null)]
        public async Task GetResourceRights_AsProviderWithoutOrganizationNumber_WithoutMatchingOrgClaim_Returns403ResourceDelegationNotAuthorized(string orgCode)
        {
            var client = CreateClient(orgCode: orgCode);

            var response = await client.GetAsync($"{Route}/resources/rights?resource={TtdResource}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            await AssertProblemCode(response, "AM-00048");
        }

        /// <summary>
        /// A service owner without an organization number delegates its own resource. The organization behind the
        /// consumer claim is still the one recorded as the actor.
        /// </summary>
        [Fact]
        public async Task AddResource_AsProviderWithoutOrganizationNumber_WithMatchingOrgClaim_Returns200AndCreatesAssignmentResource()
        {
            List<string> rightKeys = await GetAvailableRightKeys(TtdResource, orgCode: "ttd");
            var request = CreateRequest(Person(TestData.MortenDahl), Person(TestData.GreteHolm), rightKeys, TtdResource);

            var response = await CreateClient(orgCode: "ttd").PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Response body: {content}");

            var result = await response.Content.ReadFromJsonAsync<AssignmentResourceDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(result);
            Assert.Equal(TtdResourceId, result.ResourceId);

            AssignmentResource assignmentResource = await GetAssignmentResource(TestData.MortenDahl.Id, TestData.GreteHolm.Id, TtdResourceId);
            Assert.NotNull(assignmentResource);
            Assert.Equal(TestData.StorMektigTenesteeier.Id, assignmentResource.Audit_ChangedBy);
            Assert.Equal(rightKeys.Count, GetWrittenPolicyRuleCount(assignmentResource.PolicyPath));
        }

        /// <summary>
        /// ttd_inntektsopplysninger is in access list mode. An organization that is not on the access list could not
        /// use the resource, so the service owner gets 400 instead of a delegation the recipient cannot use (#4186).
        /// </summary>
        [Fact]
        public async Task AddResource_FromOrganizationNotOnAccessList_Returns400FromPartyNotOnAccessList()
        {
            List<string> rightKeys = await GetAvailableRightKeys(TtdResource, orgCode: "ttd");
            var request = CreateRequest(Organization(TestData.SvendsenAutomobil), Organization(TestData.MittRegnskap), rightKeys, TtdResource);

            var response = await CreateClient(orgCode: "ttd").PostAsJsonAsync($"{Route}/resources", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00055");
            Assert.Null(await GetRightholderAssignment(TestData.SvendsenAutomobil.Id, TestData.MittRegnskap.Id));
        }

        /// <summary>
        /// An organization on the access list of the resource can delegate it.
        /// </summary>
        [Fact]
        public async Task AddResource_FromOrganizationOnAccessList_Returns200AndCreatesAssignmentResource()
        {
            await AddResource(Organization(TestData.BakerJohnsen), Organization(TestData.RegnskapNorge), TtdResource, orgCode: "ttd");

            Assert.NotNull(await GetAssignmentResource(TestData.BakerJohnsen.Id, TestData.RegnskapNorge.Id, TtdResourceId));
        }

        /// <summary>
        /// A service owner without an organization number revokes a delegation of its own resource with the same
        /// consumer organization it delegated with. The revoke guard compares the recorded actor with that
        /// organization, so the assignment resource, the delegation policy and the assignment are removed.
        /// </summary>
        [Fact]
        public async Task RevokeResource_AsProviderWithoutOrganizationNumber_WithMatchingOrgClaim_Returns204AndRemovesAssignment()
        {
            var request = await AddResource(Person(TestData.LarsBakke), Person(TestData.HildeStrand), TtdResource, orgCode: "ttd");
            AssignmentResource assignmentResource = await GetAssignmentResource(TestData.LarsBakke.Id, TestData.HildeStrand.Id, TtdResourceId);
            Assert.NotNull(assignmentResource);

            var response = await CreateClient(orgCode: "ttd").PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.NoContent, $"Expected NoContent but got {response.StatusCode}. Response body: {content}");

            Assert.Null(await GetAssignmentResource(TestData.LarsBakke.Id, TestData.HildeStrand.Id, TtdResourceId));
            Assert.Null(await GetRightholderAssignment(TestData.LarsBakke.Id, TestData.HildeStrand.Id));
            Assert.Equal(0, GetWrittenPolicyRuleCount(assignmentResource.PolicyPath));
        }

        /// <summary>
        /// The org claim only decides who owns the resource. A token with the matching org claim but another
        /// consumer organization is a different actor, so it cannot revoke a delegation the first one made.
        /// </summary>
        [Fact]
        public async Task RevokeResource_AsProviderWithoutOrganizationNumber_WithOtherConsumerOrganization_Returns400ResourceNotRevocableFromAssignment()
        {
            var request = await AddResource(Person(TestData.SteinarAndreassen), Person(TestData.LarsBakke), TtdResource, orgCode: "ttd");

            var response = await CreateClient(TestData.BakerJohnsen.Entity.OrganizationIdentifier, orgCode: "ttd").PostAsJsonAsync($"{Route}/resources/revoke", request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertProblemCode(response, "AM-00049");
            Assert.NotNull(await GetAssignmentResource(TestData.SteinarAndreassen.Id, TestData.LarsBakke.Id, TtdResourceId));
        }

        private static ServiceOwnerResourceDelegation CreateMaskinportenSchemaRequest()
        {
            return new ServiceOwnerResourceDelegation()
            {
                From = Organization(TestData.FredriksonsFabrikk),
                To = Organization(TestData.RegnskapNorge),
                Resource = MaskinportenSchemaResource,
                RightKeys = new RightKeyListDto { DirectRightKeys = ["read"] },
            };
        }

        /// <summary>
        /// The access list of ttd_inntektsopplysninger, with Baker Johnsen as the only member, for the two actions
        /// in the resource policy. Like Resource Registry, it matches the plain action id, such as "read".
        /// </summary>
        private sealed class AccessListWithBakerJohnsenMock : IAccessListsAuthorizationClient
        {
            private static readonly string[] Actions = ["read", "requestconsent"];

            public Task<AccessListAuthorizationResponse> AuthorizePartyForAccessList(AccessListAuthorizationRequest request, CancellationToken cancellationToken = default)
            {
                bool isMember = request.Subject.Value.IsPartyUuid(out Guid partyUuid) && partyUuid == TestData.BakerJohnsen.Id
                    && request.Resource.Value.IsResourceId(out ResourceIdentifier resource) && resource.ToString() == TtdResource
                    && request.Action.Value.IsActionId(out ActionIdentifier action) && Actions.Contains(action.ToString());
                return Task.FromResult(new AccessListAuthorizationResponse
                {
                    Result = isMember ? AccessListAuthorizationResult.Authorized : AccessListAuthorizationResult.NotAuthorized,
                });
            }
        }
    }

    #endregion
}

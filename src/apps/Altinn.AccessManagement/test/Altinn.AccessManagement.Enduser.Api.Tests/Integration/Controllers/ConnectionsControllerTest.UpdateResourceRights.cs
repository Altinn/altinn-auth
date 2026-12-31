using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Xml;
using Altinn.AccessManagement.Api.Enduser.Controllers;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.Core.Repositories.Interfaces;
using Altinn.AccessManagement.Core.Services.Interfaces;
using Altinn.AccessManagement.TestUtils;
using Altinn.AccessManagement.TestUtils.Data;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessManagement.TestUtils.Mocks;
using Altinn.AccessMgmt.Core.Notifications;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.ABAC.Constants;
using Altinn.Authorization.ABAC.Utils;
using Altinn.Authorization.ABAC.Xacml;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Altinn.Authorization.Xacml.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Altinn.AccessManagement.Enduser.Api.Tests.Integration.Controllers;

/// <summary>
/// Partial test class for ConnectionsController, focused on testing the UpdateResourceRights (PUT resources/rights) endpoint
/// which updates resource rights delegations from one party to another. The tests cover successful updates by Malin (MD of Dumbo Adventures)
/// to existing rightholders, scope enforcement, and error scenarios.
/// </summary>
public partial class ConnectionsControllerTest
{
    /// <summary>
    /// Tests for <see cref="ConnectionsController.UpdateResourceRights(Guid, Guid, string, RightKeyListDto, CancellationToken)"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Seed Data:
    /// - ResourceType "Test"
    /// - Resource "Mattilsynet Bakery Service" (app_mat_mattilsynet-baker-konditorvare)
    /// - Assignment: Dumbo Adventures → Mille Hundefrisør (Rightholder)
    /// - Existing delegation: Dumbo Adventures has delegated some rights to Mille for the bakery service
    /// </para>
    /// <para>
    /// Mocks:
    /// - <see cref="ResourceRegistryClientMock"/> for resource registry policy lookups
    /// - <see cref="PolicyRetrievalPointMock"/> for XACML policy evaluation
    /// </para>
    /// <para>
    /// Actors:
    /// - Malin Emilie: managing director of Dumbo Adventures (has DAGL role, can delegate)
    /// - Mille Hundefrisør: organization with rightholder connection to Dumbo Adventures
    /// </para>
    /// <para>
    /// The tests verify that Malin can update resource rights on behalf of Dumbo Adventures to existing rightholders,
    /// that correct scopes are enforced, and that missing delegations or invalid resources produce appropriate errors.
    /// </para>
    /// </remarks>
    [IntegrationTest]
    public class UpdateResourceRights : IClassFixture<ApiFixture>
    {
        public UpdateResourceRights(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.ConfigureServices(services =>
            {
                services.AddSingleton<IPolicyRetrievalPoint, PolicyRetrievalPointMock>();
                services.AddSingleton<IPolicyFactory, PolicyFactoryMock>();
            });
            Fixture.EnsureSeedOnce<UpdateResourceRights>(db =>
            {
                var rightholderFromDumboToMille = new Assignment()
                {
                    FromId = TestData.DumboAdventures.Id,
                    ToId = TestData.MilleHundefrisor.Id,
                    RoleId = RoleConstants.Rightholder
                };

                db.Assignments.Add(rightholderFromDumboToMille);
                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient(Guid partyUuid, params string[] scopes)
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, partyUuid.ToString()));
                claims.Add(new Claim("scope", string.Join(" ", scopes)));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        /// <summary>
        /// Helper to get valid right keys via the delegation check endpoint.
        /// Malin (MD of Dumbo Adventures) performs a delegation check for the resource to discover delegatable right keys.
        /// </summary>
        private async Task<List<string>> GetDelegatableRightKeys(string resource)
        {
            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_WRITE);
            HttpResponseMessage response = await client.GetAsync(
                $"{Route}/resources/delegationcheck?party={TestData.DumboAdventures.Id}&resource={resource}",
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            string responseContent = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            ResourceCheckDto result = JsonSerializer.Deserialize<ResourceCheckDto>(responseContent, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return result.Rights
                .Where(r => r.Result)
                .Select(r => r.Right.Key)
                .ToList();
        }

        /// <summary>
        /// Helper to add initial resource rights delegation before testing updates.
        /// </summary>
        private async Task AddInitialResourceRights(string resource, List<string> rightKeys)
        {
            var body = new RightKeyListDto { DirectRightKeys = rightKeys };
            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_WRITE);

            HttpResponseMessage response = await client.PostAsJsonAsync(
                $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&to={TestData.MilleHundefrisor.Id}&resource={resource}",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        /// <summary>
        /// Malin (MD of Dumbo Adventures) updates resource rights for Mattilsynet Bakery Service delegated to Mille Hundefrisør (existing rightholder).
        /// Uses valid right keys obtained from delegation check. Expects 200 OK.
        /// </summary>
        [Fact]
        public async Task UpdateResourceRights_AsManagingDirectorToOrganization_WithValidRightKeys_Returns200WithUpdatedResourceRights()
        {
            List<string> rightKeys = await GetDelegatableRightKeys("app_mat_mattilsynet-baker-konditorvare");
            Assert.NotEmpty(rightKeys);

            // First add initial delegation
            await AddInitialResourceRights("app_mat_mattilsynet-baker-konditorvare", [rightKeys.First()]);

            // Now update with more rights
            var updateBody = new RightKeyListDto { DirectRightKeys = rightKeys.Take(2).ToList() };
            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_WRITE);

            HttpResponseMessage response = await client.PutAsJsonAsync(
                $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&to={TestData.MilleHundefrisor.Id}&resource=app_mat_mattilsynet-baker-konditorvare",
                updateBody,
                TestContext.Current.CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Response body: {responseContent}");

            // Parse the written XACML policy
            var policyFactory = Fixture.Server.Services.GetRequiredService<IPolicyFactory>() as PolicyFactoryMock;
            Assert.NotNull(policyFactory);
            Assert.NotEmpty(policyFactory.WrittenPolicies);

            // WrittenPolicies is shared by all tests in the class and is unordered,
            // so select this delegation's policy by its blob path.
            byte[] content = Assert.Single(
                policyFactory.WrittenPolicies,
                p => p.Key.Contains("mattilsynet-baker-konditorvare")).Value;
            XacmlPolicy policy;
            using (XmlReader reader = XmlReader.Create(new MemoryStream(content)))
            {
                policy = XacmlParser.ParseXacmlPolicy(reader);
            }

            // Assert rule count - should have rules for the updated rights
            Assert.NotEmpty(policy.Rules);

            // Verify subject in rules - should be Mille Hundefrisør
            foreach (XacmlRule rule in policy.Rules)
            {
                Assert.NotNull(rule.Target);
                var subjectMatches = rule.Target.AnyOf
                    .SelectMany(anyOf => anyOf.AllOf)
                    .SelectMany(allOf => allOf.Matches)
                    .Where(match => match.AttributeDesignator.Category.OriginalString == XacmlConstants.MatchAttributeCategory.Subject)
                    .ToList();
                Assert.NotEmpty(subjectMatches);

                foreach (XacmlMatch match in subjectMatches)
                {
                    Assert.Equal(TestData.MilleHundefrisor.Entity.PartyId.ToString(), match.AttributeValue.Value);
                }
            }

            // Verify resource in rules
            foreach (XacmlRule rule in policy.Rules)
            {
                var resourceMatches = rule.Target.AnyOf
                    .SelectMany(anyOf => anyOf.AllOf)
                    .SelectMany(allOf => allOf.Matches)
                    .Where(match => match.AttributeDesignator.Category.OriginalString == XacmlConstants.MatchAttributeCategory.Resource)
                    .ToList();
                Assert.NotEmpty(resourceMatches);

                var orgMatch = resourceMatches.FirstOrDefault(m => m.AttributeDesignator.AttributeId.OriginalString == AltinnXacmlConstants.MatchAttributeIdentifiers.OrgAttribute);
                Assert.NotNull(orgMatch);
                Assert.Equal("mat", orgMatch.AttributeValue.Value);

                var appMatch = resourceMatches.FirstOrDefault(m => m.AttributeDesignator.AttributeId.OriginalString == AltinnXacmlConstants.MatchAttributeIdentifiers.AppAttribute);
                Assert.NotNull(appMatch);
                Assert.Equal("mattilsynet-baker-konditorvare", appMatch.AttributeValue.Value);
            }
        }

        /// <summary>
        /// Malin (MD of Dumbo Adventures) replaces the resource rights with an empty list, which removes the resource delegation.
        /// Expects 200 OK, also when repeated, that Mille Hundefrisør is left without direct rights, and that the connection itself remains.
        /// </summary>
        [Fact]
        public async Task UpdateResourceRights_WithEmptyRightKeys_Returns200AndRemovesResourceDelegation()
        {
            List<string> rightKeys = await GetDelegatableRightKeys("app_mat_mattilsynet-baker-konditorvare");
            Assert.NotEmpty(rightKeys);

            await AddInitialResourceRights("app_mat_mattilsynet-baker-konditorvare", [rightKeys.First()]);
            await AssertBakeryDelegationExists(expected: true);

            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_WRITE);
            string url = $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&to={TestData.MilleHundefrisor.Id}&resource=app_mat_mattilsynet-baker-konditorvare";
            var updateBody = new RightKeyListDto { DirectRightKeys = [] };

            HttpResponseMessage response = await client.PutAsJsonAsync(url, updateBody, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            await AssertBakeryDelegationExists(expected: false);
            await Fixture.QueryDb(async db =>
            {
                string refId = $"{AccessRemovedNotification.Handler}_{TestData.DumboAdventures.Id}_{TestData.MilleHundefrisor.Id}";
                Assert.True(await db.OutboxMessages.AnyAsync(m => m.RefId == refId, TestContext.Current.CancellationToken));

                Assert.True(await db.Assignments.AnyAsync(
                    a => a.FromId == TestData.DumboAdventures.Id && a.ToId == TestData.MilleHundefrisor.Id && a.RoleId == RoleConstants.Rightholder.Id,
                    TestContext.Current.CancellationToken));
            });

            HttpClient readClient = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);
            HttpResponseMessage rightsResponse = await readClient.GetAsync(
                $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&from={TestData.DumboAdventures.Id}&to={TestData.MilleHundefrisor.Id}&resource=app_mat_mattilsynet-baker-konditorvare",
                TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, rightsResponse.StatusCode);

            using JsonDocument rights = JsonDocument.Parse(await rightsResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, rights.RootElement.GetProperty("directRights").GetArrayLength());

            HttpResponseMessage repeatedResponse = await client.PutAsJsonAsync(url, updateBody, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, repeatedResponse.StatusCode);
        }

        /// <summary>
        /// Malin (MD of Dumbo Adventures) updates resource rights with the list of right keys left out or null.
        /// Expects 400 BadRequest with the missing right key error, and that the delegated rights are left as they were.
        /// </summary>
        [Theory]
        [InlineData("{}")]
        [InlineData("""{ "directRightKeys": null }""")]
        public async Task UpdateResourceRights_WithMissingRightKeys_Returns400MissingRightKeyAndKeepsRights(string body)
        {
            List<string> rightKeys = await GetDelegatableRightKeys("app_mat_mattilsynet-baker-konditorvare");
            Assert.NotEmpty(rightKeys);

            await AddInitialResourceRights("app_mat_mattilsynet-baker-konditorvare", [rightKeys.First()]);

            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_WRITE);
            using var content = new StringContent(body, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await client.PutAsync(
                $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&to={TestData.MilleHundefrisor.Id}&resource=app_mat_mattilsynet-baker-konditorvare",
                content,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            Assert.Equal("AM-00033", problem.RootElement.GetProperty("code").GetString());

            await AssertBakeryDelegationExists(expected: true);
        }

        /// <summary>
        /// Malin (MD of Dumbo Adventures) sends an empty list of right keys for a receiver that does not exist.
        /// Expects 400 BadRequest with the same validation error as DELETE resources gives.
        /// </summary>
        [Fact]
        public async Task UpdateResourceRights_WithEmptyRightKeysToUnknownParty_Returns400LikeRemoveResource()
        {
            Guid unknownParty = Guid.Parse("0196b120-0000-7000-8000-0000000000ff");
            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_WRITE);

            HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
                $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&to={unknownParty}&resource=app_mat_mattilsynet-baker-konditorvare",
                new RightKeyListDto { DirectRightKeys = [] },
                TestContext.Current.CancellationToken);
            HttpResponseMessage removeResponse = await client.DeleteAsync(
                $"{Route}/resources?party={TestData.DumboAdventures.Id}&from={TestData.DumboAdventures.Id}&to={unknownParty}&resource=app_mat_mattilsynet-baker-konditorvare",
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, updateResponse.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, removeResponse.StatusCode);

            using JsonDocument updateProblem = JsonDocument.Parse(await updateResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            using JsonDocument removeProblem = JsonDocument.Parse(await removeResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            Assert.Equal(
                removeProblem.RootElement.GetProperty("validationErrors").GetRawText(),
                updateProblem.RootElement.GetProperty("validationErrors").GetRawText());
        }

        private Task AssertBakeryDelegationExists(bool expected) => Fixture.QueryDb(async db =>
        {
            bool exists = await db.AssignmentResources.AnyAsync(
                r => r.Assignment.FromId == TestData.DumboAdventures.Id
                    && r.Assignment.ToId == TestData.MilleHundefrisor.Id
                    && r.Resource.RefId == "app_mat_mattilsynet-baker-konditorvare",
                TestContext.Current.CancellationToken);

            Assert.Equal(expected, exists);
        });

        /// <summary>
        /// Malin (MD of Dumbo Adventures) tries to update resource rights for a resource that does not exist in the database.
        /// Expects 400 BadRequest with an invalid resource error.
        /// </summary>
        [Fact]
        public async Task UpdateResourceRights_WithInvalidResource_Returns400ForInvalidResource()
        {
            var body = new RightKeyListDto { DirectRightKeys = ["some-fake-right-key"] };
            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_WRITE);

            HttpResponseMessage response = await client.PutAsJsonAsync(
                $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&to={TestData.MilleHundefrisor.Id}&resource=nonexistent_resource",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Malin (MD of Dumbo Adventures) tries to update resource rights for Josephine who has no rightholder connection.
        /// The service requires an existing connection. Expects 400 BadRequest.
        /// </summary>
        [Fact(Skip = "Enable when https://github.com/Altinn/altinn-auth/issues/2716 is fixed")]
        public async Task UpdateResourceRights_ToPartyWithNoConnection_Returns400BadRequest()
        {
            List<string> rightKeys = await GetDelegatableRightKeys("app_mat_mattilsynet-baker-konditorvare");
            Assert.NotEmpty(rightKeys);

            var body = new RightKeyListDto { DirectRightKeys = [rightKeys.First()] };
            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_WRITE);

            HttpResponseMessage response = await client.PutAsJsonAsync(
                $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&to={TestData.JosephineYvonnesdottir.Id}&resource=app_mat_mattilsynet-baker-konditorvare",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Malin uses from-others read scope on an endpoint that requires to-others write scope.
        /// Expects 403 Forbidden.
        /// </summary>
        [Fact]
        public async Task UpdateResourceRights_WithReadScope_Returns403ForReadScope()
        {
            var body = new RightKeyListDto { DirectRightKeys = ["some-key"] };
            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_FROMOTHERS_READ);

            HttpResponseMessage response = await client.PutAsJsonAsync(
                $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&to={TestData.MilleHundefrisor.Id}&resource=app_mat_mattilsynet-baker-konditorvare",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        /// <summary>
        /// Malin uses from-others write scope on an endpoint that requires to-others write scope.
        /// Expects 403 Forbidden.
        /// </summary>
        [Fact]
        public async Task UpdateResourceRights_WithFromOthersWriteScope_Returns403ForFromOthersWriteScope()
        {
            var body = new RightKeyListDto { DirectRightKeys = ["some-key"] };
            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_FROMOTHERS_WRITE);

            HttpResponseMessage response = await client.PutAsJsonAsync(
                $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&to={TestData.MilleHundefrisor.Id}&resource=app_mat_mattilsynet-baker-konditorvare",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        /// <summary>
        /// Malin uses to-others read scope (not write) on an endpoint that requires to-others write scope.
        /// Expects 403 Forbidden.
        /// </summary>
        [Fact]
        public async Task UpdateResourceRights_WithToOthersReadScope_Returns403ForToOthersReadScope()
        {
            var body = new RightKeyListDto { DirectRightKeys = ["some-key"] };
            HttpClient client = CreateClient(TestData.MalinEmilie.Id, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);

            HttpResponseMessage response = await client.PutAsJsonAsync(
                $"{Route}/resources/rights?party={TestData.DumboAdventures.Id}&to={TestData.MilleHundefrisor.Id}&resource=app_mat_mattilsynet-baker-konditorvare",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }
}

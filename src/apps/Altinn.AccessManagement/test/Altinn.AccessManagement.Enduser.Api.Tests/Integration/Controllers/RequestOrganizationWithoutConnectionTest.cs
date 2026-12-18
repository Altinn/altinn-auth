using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessManagement.TestUtils;
using Altinn.AccessManagement.TestUtils.Data;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessMgmt.Core;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.Authorization.ABAC.Xacml.JsonProfile;
using Altinn.Authorization.Api.Contracts.AccessManagement.Request;
using Altinn.Authorization.ProblemDetails;
using Altinn.Common.PEP.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Altinn.AccessManagement.Enduser.Api.Tests.Integration.Controllers;

/// <summary>
/// An organization may ask another organization for access without an existing connection between
/// them, when <see cref="AccessMgmtFeatureFlags.EnableOrganizationRequestWithoutConnection"/> is on
/// (#5337). This is only in v2: v1 is deprecated, so a request between two organizations there still
/// needs a connection. Requests to or from a person still need a connection, and so does every request
/// while the flag is off.
/// </summary>
public static class RequestOrganizationWithoutConnectionTest
{
    private const string RouteV1 = "accessmanagement/api/v1/enduser/request";
    private const string RouteV2 = "accessmanagement/api/v2/enduser/request";

    // MittRegnskap asks BakerJohnsen for access. BakerJohnsen has given MittRegnskap nothing
    // (TestData.Assignments), so there is no connection between them.
    private static readonly Guid Organization = TestData.MittRegnskap.Id;
    private static readonly Guid OrganizationUser = TestData.AstridJohansen.Id;
    private static readonly Guid OtherOrganization = TestData.BakerJohnsen.Id;
    private static readonly string OtherOrganizationOrgNo = TestData.BakerJohnsen.Entity.OrganizationIdentifier;

    // A person with no connection to the organizations above, as sender, and LarsBakke,
    // managing director of BakerJohnsen, as a person recipient without a connection to MittRegnskap.
    private static readonly Guid Person = TestData.VegardSolberg.Id;
    private static readonly Guid PersonRecipient = TestData.LarsBakke.Id;

    private static readonly string PackageUrn = PackageConstants.Agriculture.Entity.Urn;
    private static readonly string Resource = TestData.TestdirektoratetCorrespondenceService.RefId;

    public static TheoryData<string> Routes => [RouteV1, RouteV2];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static void EnableRequestFeatures(ApiFixture fixture)
    {
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableRequestAssignmentPackage);
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableRequestAssignmentResource);
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableEnduserRequestV2Api);
    }

    private static HttpClient CreateClient(ApiFixture fixture, Guid userPartyUuid)
    {
        var client = fixture.Server.CreateClient();
        var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
        {
            claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, userPartyUuid.ToString()));
            claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ} {AuthzConstants.SCOPE_ENDUSER_REQUESTS_WRITE}"));
        });
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
        return client;
    }

    private static Task<HttpResponseMessage> PostPackageRequest(HttpClient client, string route, Guid party, Guid to)
        => client.PostAsync($"{route}/package?party={party}&to={to}&package={PackageUrn}", null, Ct);

    private static Task<HttpResponseMessage> PostResourceRequest(HttpClient client, string route, Guid party, Guid to)
        => client.PostAsync($"{route}/resource?party={party}&to={to}&resource={Resource}", null, Ct);

    private static async Task AssertConnectionNotFound(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected BadRequest but got {response.StatusCode}. Response body: {content}");

        var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(problem);
        Assert.Contains(problem.Errors, e => e.ErrorCode == ValidationErrors.RequestConnectionNotFound.ErrorCode);
    }

    private static async Task AssertInvalidQueryParameterOn(HttpResponseMessage response, string field)
    {
        var content = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected BadRequest but got {response.StatusCode}. Response body: {content}");

        var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(problem);
        var error = Assert.Single(problem.Errors);
        Assert.Equal(ValidationErrors.InvalidQueryParameter.ErrorCode, error.ErrorCode);
        Assert.Equal($"/{field}", Assert.Single(error.Paths));
    }

    private static async Task AssertPendingFrom(HttpResponseMessage response, Guid from, Guid to)
    {
        var content = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Response body: {content}");

        using var json = JsonDocument.Parse(content);
        Assert.Equal(from, json.RootElement.GetProperty("from").GetProperty("id").GetGuid());
        Assert.Equal(to, json.RootElement.GetProperty("to").GetProperty("id").GetGuid());
        Assert.Equal(nameof(RequestStatus.Pending), json.RootElement.GetProperty("status").GetString(), ignoreCase: true);
    }

    /// <summary>
    /// With the flag on, the connection check no longer applies between two organizations in v2.
    /// </summary>
    [IntegrationTest]
    public class FlagOn : IClassFixture<ApiFixture>
    {
        public FlagOn(ApiFixture fixture)
        {
            Fixture = fixture;
            EnableRequestFeatures(fixture);
            fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableOrganizationRequestWithoutConnection);
        }

        public ApiFixture Fixture { get; }

        [Fact]
        public async Task OrganizationToOrganization_PackageRequest_ReturnsPending()
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await PostPackageRequest(client, RouteV2, Organization, OtherOrganization);

            await AssertPendingFrom(response, Organization, OtherOrganization);
        }

        [Fact]
        public async Task OrganizationToOrganization_ResourceRequest_ReturnsPending()
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await PostResourceRequest(client, RouteV2, Organization, OtherOrganization);

            await AssertPendingFrom(response, Organization, OtherOrganization);
        }

        // Approving creates the rightholder assignment the package is given on. A package the approver cannot give
        // must fail before that, or the failed approval leaves a connection between two organizations that had none.
        // The PDP mock lets Person approve for OtherOrganization, but Person has no roles there, so the delegation
        // check finds nothing Person can give.
        [Fact]
        public async Task OrganizationToOrganization_ApprovalThatFails_LeavesNoConnection()
        {
            var sender = CreateClient(Fixture, OrganizationUser);
            var created = await sender.PostAsync($"{RouteV2}/package?party={Organization}&to={OtherOrganization}&package={PackageUrn}", null, Ct);
            var createdContent = await created.Content.ReadAsStringAsync(Ct);
            Assert.True(created.StatusCode == HttpStatusCode.OK, $"Expected OK but got {created.StatusCode}. Response body: {createdContent}");
            using var json = JsonDocument.Parse(createdContent);
            var id = json.RootElement.GetProperty("id").GetGuid();

            var approver = CreateClient(Fixture, Person);
            var response = await approver.PutAsync($"{RouteV2}/received/approve?party={OtherOrganization}&id={id}", null, Ct);

            Assert.False(response.IsSuccessStatusCode, $"Expected the approval to fail, got {response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
            await Fixture.QueryDb(async db =>
            {
                var connected = await db.Assignments.AnyAsync(a => a.FromId == OtherOrganization && a.ToId == Organization && a.RoleId == RoleConstants.Rightholder.Id, Ct);
                Assert.False(connected, "The failed approval left a rightholder assignment between the organizations.");
            });
        }

        [Fact]
        public async Task V1_OrganizationToOrganization_PackageRequest_Returns400ConnectionNotFound()
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await PostPackageRequest(client, RouteV1, Organization, OtherOrganization);

            await AssertConnectionNotFound(response);
        }

        [Fact]
        public async Task V1_OrganizationToOrganization_ResourceRequest_Returns400ConnectionNotFound()
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await PostResourceRequest(client, RouteV1, Organization, OtherOrganization);

            await AssertConnectionNotFound(response);
        }

        [Theory]
        [MemberData(nameof(Routes), MemberType = typeof(RequestOrganizationWithoutConnectionTest))]
        public async Task OrganizationToPerson_WithoutConnection_Returns400ConnectionNotFound(string route)
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await PostResourceRequest(client, route, Organization, PersonRecipient);

            await AssertConnectionNotFound(response);
        }

        [Theory]
        [MemberData(nameof(Routes), MemberType = typeof(RequestOrganizationWithoutConnectionTest))]
        public async Task PersonToOrganization_WithoutConnection_Returns400ConnectionNotFound(string route)
        {
            var client = CreateClient(Fixture, Person);

            var response = await PostPackageRequest(client, route, Person, OtherOrganization);

            await AssertConnectionNotFound(response);
        }
    }

    /// <summary>
    /// With the flag off, which is the default, a request between two organizations still needs a connection.
    /// The flag is turned off here rather than left to the configuration, so the tests do not depend on it.
    /// <c>toOrg</c> belongs to the same feature, so with the flag off v2 rejects it and requires <c>to</c>.
    /// </summary>
    [IntegrationTest]
    public class FlagOff : IClassFixture<ApiFixture>
    {
        public FlagOff(ApiFixture fixture)
        {
            Fixture = fixture;
            EnableRequestFeatures(fixture);
            fixture.WithDisabledFeatureFlag(AccessMgmtFeatureFlags.EnableOrganizationRequestWithoutConnection);
        }

        public ApiFixture Fixture { get; }

        [Theory]
        [MemberData(nameof(Routes), MemberType = typeof(RequestOrganizationWithoutConnectionTest))]
        public async Task OrganizationToOrganization_PackageRequest_Returns400ConnectionNotFound(string route)
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await PostPackageRequest(client, route, Organization, OtherOrganization);

            await AssertConnectionNotFound(response);
        }

        [Theory]
        [MemberData(nameof(Routes), MemberType = typeof(RequestOrganizationWithoutConnectionTest))]
        public async Task OrganizationToOrganization_ResourceRequest_Returns400ConnectionNotFound(string route)
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await PostResourceRequest(client, route, Organization, OtherOrganization);

            await AssertConnectionNotFound(response);
        }

        // toOrg is part of the feature, so with the flag off it is rejected, also for a recipient with a connection.
        [Fact]
        public async Task PackageRequest_WithToOrg_Returns400OnToOrg()
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await client.PostAsync($"{RouteV2}/package?party={Organization}&toOrg={OtherOrganizationOrgNo}&package={PackageUrn}", null, Ct);

            await AssertInvalidQueryParameterOn(response, "toOrg");
        }

        [Fact]
        public async Task ResourceRequest_WithToOrg_Returns400OnToOrg()
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await client.PostAsync($"{RouteV2}/resource?party={Organization}&toOrg={OtherOrganizationOrgNo}&resource={Resource}", null, Ct);

            await AssertInvalidQueryParameterOn(response, "toOrg");
        }

        [Fact]
        public async Task PackageRequest_WithoutTo_Returns400OnTo()
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await client.PostAsync($"{RouteV2}/package?party={Organization}&package={PackageUrn}", null, Ct);

            await AssertInvalidQueryParameterOn(response, "to");
        }
    }

    /// <summary>
    /// Removing the connection check does not remove the requirement to act for the party: the PDP
    /// must permit write on <c>altinn_access_management</c>, which the Tilgangsstyrer and
    /// Hovedadministrator packages give. The role mapping lives in the resource policy in Resource
    /// Registry, so here the PDP denies and the endpoint must answer 403.
    /// </summary>
    [IntegrationTest]
    public class FlagOnPdpDenies : IClassFixture<ApiFixture>
    {
        public FlagOnPdpDenies(ApiFixture fixture)
        {
            Fixture = fixture;
            EnableRequestFeatures(fixture);
            fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableOrganizationRequestWithoutConnection);
            fixture.ConfigureServices(services =>
            {
                services.RemoveAll<IPDP>();
                services.AddSingleton<IPDP, DenyPdp>();
            });
        }

        public ApiFixture Fixture { get; }

        [Theory]
        [MemberData(nameof(Routes), MemberType = typeof(RequestOrganizationWithoutConnectionTest))]
        public async Task OrganizationToOrganization_PackageRequest_Returns403(string route)
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await PostPackageRequest(client, route, Organization, OtherOrganization);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Theory]
        [MemberData(nameof(Routes), MemberType = typeof(RequestOrganizationWithoutConnectionTest))]
        public async Task OrganizationToOrganization_ResourceRequest_Returns403(string route)
        {
            var client = CreateClient(Fixture, OrganizationUser);

            var response = await PostResourceRequest(client, route, Organization, OtherOrganization);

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
}

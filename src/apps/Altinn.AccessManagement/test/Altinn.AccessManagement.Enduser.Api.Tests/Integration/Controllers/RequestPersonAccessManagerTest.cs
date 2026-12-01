using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.TestUtils;
using Altinn.AccessManagement.TestUtils.Data;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessMgmt.Core;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.ABAC.Xacml.JsonProfile;
using Altinn.Authorization.Api.Contracts.AccessManagement.Request;
using Altinn.Common.PEP.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Altinn.AccessManagement.Enduser.Api.Tests.Integration.Controllers;

/// <summary>
/// An access manager for a private person may view and process the requests the person has
/// received, but not the requests the person has sent (#3726). The person themselves and access
/// managers for organizations keep access to both. Runs every case against v1 and v2, which share
/// the actions through the request base controller. The fixture's PDP permits everything, so the
/// person access-manager rule is what decides each case.
/// </summary>
[IntegrationTest]
public class RequestPersonAccessManagerTest : IClassFixture<ApiFixture>
{
    private const string RouteV1 = "accessmanagement/api/v1/enduser/request";
    private const string RouteV2 = "accessmanagement/api/v2/enduser/request";

    // The person whose requests are administered, and the person managing access for them.
    private static readonly Guid Person = TestData.SteinarAndreassen.Id;
    private static readonly Guid AccessManager = TestData.OddHalvorsen.Id;

    // Someone who asks the person for access.
    private static readonly Guid Requester = TestData.HelgeNilsen.Id;

    // An organization that has sent a request, and the organization it asked.
    private static readonly Guid Organization = TestData.DumboAdventures.Id;
    private static readonly Guid OtherOrganization = TestData.RpcAS.Id;

    private static readonly Guid SentPendingId = Guid.Parse("0196b0f1-0000-7000-8000-000000000001");
    private static readonly Guid SentDraftId = Guid.Parse("0196b0f1-0000-7000-8000-000000000002");
    private static readonly Guid ReceivedPendingId = Guid.Parse("0196b0f1-0000-7000-8000-000000000003");
    private static readonly Guid ReceivedToRejectV1Id = Guid.Parse("0196b0f1-0000-7000-8000-000000000004");
    private static readonly Guid ReceivedToRejectV2Id = Guid.Parse("0196b0f1-0000-7000-8000-000000000005");
    private static readonly Guid OrganizationSentPendingId = Guid.Parse("0196b0f1-0000-7000-8000-000000000006");
    private static readonly Guid ReceivedToApproveV1Id = Guid.Parse("0196b0f1-0000-7000-8000-000000000007");
    private static readonly Guid ReceivedToApproveV2Id = Guid.Parse("0196b0f1-0000-7000-8000-000000000008");

    public RequestPersonAccessManagerTest(ApiFixture fixture)
    {
        Fixture = fixture;
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableRequestAssignmentPackage);
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableRequestAssignmentResource);
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableEnduserRequestV2Api);
        fixture.EnsureSeedOnce<RequestPersonAccessManagerTest>(db =>
        {
            var sent = new RequestAssignment { FromId = Person, ToId = OtherOrganization, ById = Person, RoleId = RoleConstants.Rightholder };
            var received = new RequestAssignment { FromId = Requester, ToId = Person, ById = Requester, RoleId = RoleConstants.Rightholder };
            var organizationSent = new RequestAssignment { FromId = Organization, ToId = OtherOrganization, ById = Organization, RoleId = RoleConstants.Rightholder };
            db.RequestAssignments.AddRange(sent, received, organizationSent);
            db.SaveChanges();

            db.RequestAssignmentPackages.AddRange(
                Package(SentPendingId, sent, PackageConstants.Agriculture.Id, RequestStatusV2.Pending),
                Package(SentDraftId, sent, PackageConstants.Fishing.Id, RequestStatusV2.Draft),
                Package(ReceivedPendingId, received, PackageConstants.Agriculture.Id, RequestStatusV2.Pending),
                Package(ReceivedToRejectV1Id, received, PackageConstants.Fishing.Id, RequestStatusV2.Pending),
                Package(ReceivedToRejectV2Id, received, PackageConstants.Forestry.Id, RequestStatusV2.Pending),
                Package(OrganizationSentPendingId, organizationSent, PackageConstants.Agriculture.Id, RequestStatusV2.Pending));

            // Approval delegates the package from the person, so it must be one a person can give.
            db.RequestAssignmentPackages.AddRange(
                Package(ReceivedToApproveV1Id, received, PackageConstants.InnbyggerPensjon.Id, RequestStatusV2.Pending),
                Package(ReceivedToApproveV2Id, received, PackageConstants.InnbyggerUtdanning.Id, RequestStatusV2.Pending));
            db.SaveChanges();
        });
    }

    public ApiFixture Fixture { get; }

    public static TheoryData<string> Routes => [RouteV1, RouteV2];

    private static RequestAssignmentPackage Package(Guid id, RequestAssignment assignment, Guid packageId, RequestStatusV2 status) => new()
    {
        Id = id,
        AssignmentId = assignment.Id,
        PackageId = packageId,
        Status = status,
    };

    private HttpClient CreateClient(Guid partyUuid)
    {
        var client = Fixture.Server.CreateClient();
        var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
        {
            claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, partyUuid.ToString()));

            // The draft endpoint takes the portal scope only; the others take the requests scopes.
            claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_PORTAL_ENDUSER} {AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ} {AuthzConstants.SCOPE_ENDUSER_REQUESTS_WRITE}"));
        });
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
        return client;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Asserts that the request got past authorization and was rejected by validation with the given
    /// code, so a 401, 403 or 500 fails the test.
    /// </summary>
    private static async Task AssertValidationProblem(HttpResponseMessage response, string code)
    {
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected BadRequest but got {response.StatusCode}. Body: {body}");
        Assert.True(body.Contains(code, StringComparison.Ordinal), $"Expected problem code {code}. Body: {body}");
    }

    #region Sent requests: denied to an access manager for a person

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_GetSent_Returns403(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}/sent?party={Person}", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_GetSentCount_Returns403(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}/sent/count?party={Person}", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_GetSentRequestById_Returns403(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}?party={Person}&id={SentPendingId}", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_GetDraft_Returns403(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}/draft?id={SentDraftId}", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_ConfirmDraft_Returns403(string route)
    {
        var response = await CreateClient(AccessManager).PutAsync($"{route}/draft/confirm?party={Person}&id={SentDraftId}", null, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_Withdraw_Returns403(string route)
    {
        var response = await CreateClient(AccessManager).PutAsync($"{route}/sent/withdraw?party={Person}&id={SentPendingId}", null, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AccessManagerForPerson_ChangeSentResourceRequest_Returns403()
    {
        var response = await CreateClient(AccessManager).PutAsJsonAsync(
            $"{RouteV2}/sent/resource?party={Person}&id={SentPendingId}",
            new { requestedRightKeys = new[] { "read" } },
            Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_CreatePackageRequest_Returns403(string route)
    {
        var response = await CreateClient(AccessManager).PostAsync(
            $"{route}/package?party={Person}&to={OtherOrganization}&package={PackageConstants.Agriculture.Entity.Urn}",
            null,
            Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_CreateResourceRequest_Returns403(string route)
    {
        var response = await CreateClient(AccessManager).PostAsync(
            $"{route}/resource?party={Person}&to={OtherOrganization}&resource=any-resource",
            null,
            Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// An access manager for an organization may still send requests for it. The parties have no
    /// connection, so the request is rejected by validation, after authorization let it through.
    /// </summary>
    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForOrganization_CreatePackageRequest_ReturnsValidationProblem(string route)
    {
        var response = await CreateClient(AccessManager).PostAsync(
            $"{route}/package?party={Organization}&to={OtherOrganization}&package={PackageConstants.Agriculture.Entity.Urn}",
            null,
            Ct);

        await AssertValidationProblem(response, "AM.VLD-00041");
    }

    /// <summary>
    /// The sent routes take their direction from the route, so no query parameter can turn them
    /// into the received direction.
    /// </summary>
    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_GetSentWithDirectionAndFilters_Returns403(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}/sent?party={Person}&to={Person}&from={Person}&direction=to", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    #endregion

    #region Received requests: kept for an access manager for a person

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_GetReceived_Returns200(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}/received?party={Person}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains(ReceivedPendingId.ToString(), body);
        Assert.DoesNotContain(SentPendingId.ToString(), body);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_GetReceivedCount_Returns200(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}/received/count?party={Person}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await response.Content.ReadFromJsonAsync<int>(Ct) > 0);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_GetReceivedRequestById_Returns200(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}?party={Person}&id={ReceivedPendingId}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>
    /// An access manager for a person may approve the requests the person received. The access
    /// manager has no package to give for the person here, so the delegation is rejected by
    /// validation, after authorization let it through.
    /// </summary>
    [Fact]
    public async Task AccessManagerForPerson_ApproveReceived_V1_ReturnsValidationProblem()
    {
        var response = await CreateClient(AccessManager).PutAsync($"{RouteV1}/received/approve?party={Person}&id={ReceivedToApproveV1Id}", null, Ct);

        await AssertValidationProblem(response, "AM.VLD-00026");
    }

    [Fact]
    public async Task AccessManagerForPerson_ApproveReceived_V2_ReturnsValidationProblem()
    {
        var response = await CreateClient(AccessManager).PutAsync($"{RouteV2}/received/approve?party={Person}&id={ReceivedToApproveV2Id}", null, Ct);

        await AssertValidationProblem(response, "AM.VLD-00026");
    }

    [Fact]
    public async Task AccessManagerForPerson_RejectReceived_V1_Returns200()
    {
        var response = await CreateClient(AccessManager).PutAsync($"{RouteV1}/received/reject?party={Person}&id={ReceivedToRejectV1Id}", null, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AccessManagerForPerson_RejectReceived_V2_Returns200()
    {
        var response = await CreateClient(AccessManager).PutAsync($"{RouteV2}/received/reject?party={Person}&id={ReceivedToRejectV2Id}", null, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    #endregion

    #region The person themselves and access managers for organizations keep access

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Self_GetSent_Returns200(string route)
    {
        var response = await CreateClient(Person).GetAsync($"{route}/sent?party={Person}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(SentPendingId.ToString(), await response.Content.ReadAsStringAsync(Ct));
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Self_GetSentRequestById_Returns200(string route)
    {
        var response = await CreateClient(Person).GetAsync($"{route}?party={Person}&id={SentPendingId}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Self_GetDraft_Returns200(string route)
    {
        var response = await CreateClient(Person).GetAsync($"{route}/draft?id={SentDraftId}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForOrganization_GetSent_Returns200(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}/sent?party={Organization}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(OrganizationSentPendingId.ToString(), await response.Content.ReadAsStringAsync(Ct));
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForOrganization_GetSentCount_Returns200(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}/sent/count?party={Organization}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForOrganization_GetSentRequestById_Returns200(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}?party={Organization}&id={OrganizationSentPendingId}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    #endregion

    #region Scope

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Self_GetSent_WithoutRequestsScope_Returns403(string route)
    {
        var client = Fixture.Server.CreateClient();
        var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
        {
            claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, Person.ToString()));
            claims.Add(new Claim("scope", AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ));
        });
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

        var response = await client.GetAsync($"{route}/sent?party={Person}", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    #endregion

    #region Query parameters cannot bypass the rule

    /// <summary>
    /// The model binder takes the first party, the person, while the person rule cannot read a
    /// repeated party and leaves the decision to the PDP policy, which denies it.
    /// </summary>
    [Theory]
    [MemberData(nameof(Routes))]
    public async Task AccessManagerForPerson_GetSentWithRepeatedParty_Returns403(string route)
    {
        var response = await CreateClient(AccessManager).GetAsync($"{route}/sent?party={Person}&party={AccessManager}", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    #endregion

    /// <summary>
    /// The person rule only narrows access: an access manager for a person still needs a permit
    /// from the PDP for the person's received requests.
    /// </summary>
    [IntegrationTest]
    public class PdpDenies : IClassFixture<ApiFixture>
    {
        public PdpDenies(ApiFixture fixture)
        {
            Fixture = fixture;
            fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableRequestAssignmentPackage);
            fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableRequestAssignmentResource);
            fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableEnduserRequestV2Api);
            fixture.ConfigureServices(services =>
            {
                services.RemoveAll<IPDP>();
                services.AddSingleton<IPDP, DenyPdp>();
            });
        }

        public ApiFixture Fixture { get; }

        [Theory]
        [MemberData(nameof(Routes), MemberType = typeof(RequestPersonAccessManagerTest))]
        public async Task AccessManagerForPerson_GetReceived_Returns403(string route)
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, AccessManager.ToString()));
                claims.Add(new Claim("scope", $"{AuthzConstants.SCOPE_PORTAL_ENDUSER} {AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ}"));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

            var response = await client.GetAsync($"{route}/received?party={Person}", Ct);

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

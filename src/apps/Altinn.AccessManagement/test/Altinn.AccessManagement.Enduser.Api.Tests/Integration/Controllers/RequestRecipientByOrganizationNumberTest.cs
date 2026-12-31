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
using Altinn.Authorization.Api.Contracts.AccessManagement.Request;
using Altinn.Authorization.ProblemDetails;

namespace Altinn.AccessManagement.Enduser.Api.Tests.Integration.Controllers;

/// <summary>
/// The recipient of a new request can be given as an organization number (<c>toOrg</c>) instead of
/// a party UUID (<c>to</c>), since vendors only know their customers' organization numbers (#5337).
/// Exactly one of them must be given. This is only in v2: v1 is deprecated and still requires <c>to</c>.
/// </summary>
[IntegrationTest]
public class RequestRecipientByOrganizationNumberTest : IClassFixture<ApiFixture>
{
    private const string RouteV1 = "accessmanagement/api/v1/enduser/request";
    private const string RouteV2 = "accessmanagement/api/v2/enduser/request";

    // MittRegnskap asks BakerJohnsen for access, with requests without a connection enabled,
    // so the connection check does not get in the way of the recipient lookup.
    private static readonly Guid Organization = TestData.MittRegnskap.Id;
    private static readonly Guid OrganizationUser = TestData.AstridJohansen.Id;
    private static readonly Guid Recipient = TestData.BakerJohnsen.Id;
    private static readonly string RecipientOrgNo = TestData.BakerJohnsen.Entity.OrganizationIdentifier;

    // A person with no connection to BakerJohnsen. A request from a person still needs a connection,
    // so it shows where a missing connection is reported.
    private static readonly Guid Person = TestData.VegardSolberg.Id;

    // A valid organization number (correct check digit) that no organization in the test data has.
    private const string UnknownOrgNo = "998877660";

    private static readonly string PackageUrn = PackageConstants.Agriculture.Entity.Urn;
    private static readonly string Resource = TestData.TestdirektoratetCorrespondenceService.RefId;

    public RequestRecipientByOrganizationNumberTest(ApiFixture fixture)
    {
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableRequestAssignmentPackage);
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableRequestAssignmentResource);
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableEnduserRequestV2Api);
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableOrganizationRequestWithoutConnection);
        Client = CreateClient(fixture, OrganizationUser);
        PersonClient = CreateClient(fixture, Person);
    }

    private HttpClient Client { get; }

    private HttpClient PersonClient { get; }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PackageRequest_WithToOrg_ReturnsPendingToThatOrganization()
    {
        var response = await Client.PostAsync($"{RouteV2}/package?party={Organization}&toOrg={RecipientOrgNo}&package={PackageUrn}", null, Ct);

        await AssertPendingFrom(response, Organization, Recipient);
    }

    [Fact]
    public async Task ResourceRequest_WithToOrg_ReturnsPendingToThatOrganization()
    {
        var response = await Client.PostAsync($"{RouteV2}/resource?party={Organization}&toOrg={RecipientOrgNo}&resource={Resource}", null, Ct);

        await AssertPendingFrom(response, Organization, Recipient);
    }

    [Fact]
    public async Task PackageRequest_WithBothToAndToOrg_Returns400InvalidQueryParameter()
    {
        var response = await Client.PostAsync($"{RouteV2}/package?party={Organization}&to={Recipient}&toOrg={RecipientOrgNo}&package={PackageUrn}", null, Ct);

        await AssertValidationError(response, ValidationErrors.InvalidQueryParameter.ErrorCode);
    }

    [Fact]
    public async Task ResourceRequest_WithNeitherToNorToOrg_Returns400InvalidQueryParameter()
    {
        var response = await Client.PostAsync($"{RouteV2}/resource?party={Organization}&resource={Resource}", null, Ct);

        await AssertValidationError(response, ValidationErrors.InvalidQueryParameter.ErrorCode);
    }

    [Fact]
    public async Task PackageRequest_WithMalformedToOrg_Returns400InvalidQueryParameter()
    {
        // Nine digits, but the check digit is wrong.
        var response = await Client.PostAsync($"{RouteV2}/package?party={Organization}&toOrg=913456789&package={PackageUrn}", null, Ct);

        await AssertValidationError(response, ValidationErrors.InvalidQueryParameter.ErrorCode);
    }

    [Fact]
    public async Task ResourceRequest_WithUnknownToOrg_Returns400EntityNotExists()
    {
        var response = await Client.PostAsync($"{RouteV2}/resource?party={Organization}&toOrg={UnknownOrgNo}&resource={Resource}", null, Ct);

        await AssertValidationError(response, ValidationErrors.EntityNotExists.ErrorCode);
    }

    [Fact]
    public async Task PackageRequest_WithToOrgAndNoConnection_ReportsToOrgWithoutTheRecipientUuid()
    {
        var response = await PersonClient.PostAsync($"{RouteV2}/package?party={Person}&toOrg={RecipientOrgNo}&package={PackageUrn}", null, Ct);

        await AssertConnectionNotFoundOn(response, "toOrg", RecipientOrgNo);
    }

    [Fact]
    public async Task ResourceRequest_WithToOrgAndNoConnection_ReportsToOrgWithoutTheRecipientUuid()
    {
        var response = await PersonClient.PostAsync($"{RouteV2}/resource?party={Person}&toOrg={RecipientOrgNo}&resource={Resource}", null, Ct);

        await AssertConnectionNotFoundOn(response, "toOrg", RecipientOrgNo);
    }

    [Fact]
    public async Task PackageRequest_WithToAndNoConnection_ReportsTo()
    {
        var response = await PersonClient.PostAsync($"{RouteV2}/package?party={Person}&to={Recipient}&package={PackageUrn}", null, Ct);

        await AssertConnectionNotFoundOn(response, "to", Recipient.ToString());
    }

    [Fact]
    public async Task V1_PackageRequest_WithToOrg_Returns400()
    {
        var response = await Client.PostAsync($"{RouteV1}/package?party={Organization}&toOrg={RecipientOrgNo}&package={PackageUrn}", null, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task V1_ResourceRequest_WithToOrg_Returns400()
    {
        var response = await Client.PostAsync($"{RouteV1}/resource?party={Organization}&toOrg={RecipientOrgNo}&resource={Resource}", null, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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

    private static async Task AssertValidationError(HttpResponseMessage response, ErrorCode errorCode)
    {
        var content = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected BadRequest but got {response.StatusCode}. Response body: {content}");

        var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(problem);
        Assert.Contains(problem.Errors, e => e.ErrorCode == errorCode);
    }

    private static async Task AssertConnectionNotFoundOn(HttpResponseMessage response, string field, string value)
    {
        var content = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"Expected BadRequest but got {response.StatusCode}. Response body: {content}");

        var problem = JsonSerializer.Deserialize<AltinnValidationProblemDetails>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(problem);
        var error = Assert.Single(problem.Errors, e => e.ErrorCode == ValidationErrors.RequestConnectionNotFound.ErrorCode);
        Assert.Equal($"/{field}", Assert.Single(error.Paths));
        Assert.Contains($"{field}:'{value}'", error.Extensions[field]?.ToString());

        if (field != "to")
        {
            // The caller gave an organization number, so the answer must not reveal the party UUID behind it.
            Assert.DoesNotContain(Recipient.ToString(), content, StringComparison.OrdinalIgnoreCase);
        }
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
}

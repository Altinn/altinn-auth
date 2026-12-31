using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.Core.Models;
using Altinn.AccessManagement.TestUtils;
using Altinn.AccessManagement.TestUtils.Data;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessMgmt.Core;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.Api.Contracts.AccessManagement.ActivityLog;
using Altinn.Authorization.Api.Contracts.AccessManagement.Request;

namespace Altinn.AccessManagement.Enduser.Api.Tests.Integration.Controllers;

/// <summary>
/// HTTP integration tests for the enduser activity log areas, pinning the authorization
/// boundary and validation that only exist at the HTTP level: the directional scope keyed on
/// the required direction parameter, missing/via direction, from/to as plain filters that may
/// equal the party, typeId values outside the area, and the party anchor surviving an
/// own-field filter lookup. Log content semantics are covered by the service-level
/// integration tests.
/// </summary>
/// <remarks>
/// Seed data (own parties from the shared catalog, own assignments):
/// - Verdiq AS -> Paula: Agent assignment (connections slice, Verdiq outgoing)
/// - Verdiq AS -> Ørsta: Agent assignment (second outgoing connection, so paging has a next page)
/// - Nordis AS -> Verdiq AS: Rightholder assignment (Verdiq incoming, pins the anchor)
/// - Nordis AS -> Ørsta: Supplier assignment (the Maskinporten schema slice)
/// - Verdiq AS -> Paula: pending package request (the request area, same pair as the Agent
///   assignment so area separation is exercised)
/// </remarks>
[IntegrationTest]
public class ActivityLogControllerTest : IClassFixture<ApiFixture>
{
    private const string ConnectionsRoute = "accessmanagement/api/v2/enduser/connections/activitylog";

    private const string MaskinportenRoute = "accessmanagement/api/v2/enduser/maskinporten/activitylog";

    private const string RequestRoute = "accessmanagement/api/v2/enduser/request/activitylog";

    private const string PlatformHostname = "test.altinn.cloud";

    private static readonly Guid Verdiq = TestEntities.OrganizationVerdiqAS.Id;
    private static readonly Guid Nordis = TestEntities.OrganizationNordisAS.Id;
    private static readonly Guid Paula = TestEntities.PersonPaula.Id;
    private static readonly Guid Orsta = TestEntities.OrganizationOrsta.Id;

    // A user acting for another party; the fixture's PDP permits everything, so the person
    // access-manager rule decides what this user may read.
    private static readonly Guid AccessManagerForPerson = Guid.Parse("0196b0f2-0000-7000-8000-000000000001");

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public ActivityLogControllerTest(ApiFixture fixture)
    {
        Fixture = fixture;
        Fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableEnduserConnectionsActivityLogApi);
        Fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableEnduserMaskinportenActivityLogApi);
        Fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableEnduserRequestActivityLogApi);
        Fixture.WithInMemoryAppsettings(dict => dict["GeneralSettings:Hostname"] = PlatformHostname);
        Fixture.EnsureSeedOnce<ActivityLogControllerTest>(db =>
        {
            db.Assignments.AddRange(
                new Assignment { FromId = Verdiq, ToId = Paula, RoleId = RoleConstants.Agent },
                new Assignment { FromId = Verdiq, ToId = Orsta, RoleId = RoleConstants.Agent },
                new Assignment { FromId = Nordis, ToId = Verdiq, RoleId = RoleConstants.Rightholder },
                new Assignment { FromId = Nordis, ToId = Orsta, RoleId = RoleConstants.Supplier });

            var request = new RequestAssignment { FromId = Verdiq, ToId = Paula, RoleId = RoleConstants.Rightholder, ById = Paula };
            db.RequestAssignments.Add(request);
            db.RequestAssignmentPackages.Add(new RequestAssignmentPackage
            {
                AssignmentId = request.Id,
                PackageId = db.Packages.OrderBy(p => p.Id).First().Id,
                Status = RequestStatusV2.Pending,
            });

            db.SaveChanges();
        });
    }

    private ApiFixture Fixture { get; }

    [Fact]
    public async Task Connections_DirectionFrom_WithToOthersScope_Returns200()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);

        var response = await client.GetAsync($"{ConnectionsRoute}?party={Verdiq}&direction=from", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, e => e.ToId == Paula);
        Assert.DoesNotContain(result.Items, e => e.FromId == Nordis);
    }

    [Fact]
    public async Task Connections_DirectionFrom_WithFromOthersScope_Returns403()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_FROMOTHERS_READ);

        var response = await client.GetAsync($"{ConnectionsRoute}?party={Verdiq}&direction=from", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Connections_DirectionTo_WithFromOthersScope_Returns200()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_FROMOTHERS_READ);

        var response = await client.GetAsync($"{ConnectionsRoute}?party={Verdiq}&direction=to", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, e => e.FromId == Nordis);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("nb", "Rettighetshaver")]
    [InlineData("en", "Rightholder")]
    [InlineData("nn", "Rettshavar")]
    public async Task Connections_Enrich_FillsRoleNameInAcceptLanguage(string acceptLanguage, string expectedRoleName)
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_FROMOTHERS_READ);
        if (acceptLanguage is not null)
        {
            client.DefaultRequestHeaders.Add("Accept-Language", acceptLanguage);
        }

        // Null language means no enrich: the role id is served without a name.
        var enrich = acceptLanguage is not null ? "&enrich=true" : string.Empty;
        var response = await client.GetAsync($"{ConnectionsRoute}?party={Verdiq}&direction=to&from={Nordis}{enrich}", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        var entry = Assert.Single(result.Items, e => e.RoleId == RoleConstants.Rightholder.Id);
        Assert.Equal(expectedRoleName, entry.RoleName);
    }

    [Fact]
    public async Task Connections_DirectionTo_WithToOthersScope_Returns403()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);

        var response = await client.GetAsync($"{ConnectionsRoute}?party={Verdiq}&direction=to", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// Missing direction fails the directional scope rules before validation, like the
    /// connections endpoints behave for an unanchored query.
    /// </summary>
    [Fact]
    public async Task Connections_MissingDirection_Returns403()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_FROMOTHERS_READ);

        var response = await client.GetAsync($"{ConnectionsRoute}?party={Verdiq}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// from/to are plain filters and may equal the party: the party's own side is overwritten
    /// by the anchor, so filtering the counterpart side to the party itself is a valid
    /// (self-events) query, not an error.
    /// </summary>
    [Fact]
    public async Task Connections_DirectionFrom_WithToFilterEqualToParty_Returns200()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);

        var response = await client.GetAsync($"{ConnectionsRoute}?party={Verdiq}&direction=from&to={Verdiq}", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.DoesNotContain(result.Items, e => e.ToId == Paula);
    }

    /// <summary>
    /// The bound model must ignore prefixed keys (query.party=…): the authorization handlers
    /// read the raw party/direction keys, so binding from the prefixed ones would let a
    /// caller authorize one party and query another.
    /// </summary>
    [Fact]
    public async Task Connections_ConflictingPrefixedParameters_AreIgnored()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);

        var response = await client.GetAsync(
            $"{ConnectionsRoute}?party={Verdiq}&direction=from&query.party={Nordis}&query.direction=from",
            TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, e => e.FromId == Verdiq);
        Assert.DoesNotContain(result.Items, e => e.FromId == Nordis);
    }

    /// <summary>
    /// The next link must be absolute with the configured platform hostname as authority,
    /// not the request's host: behind the proxy chain that host has surfaced an internal
    /// address (#4663).
    /// </summary>
    [Fact]
    public async Task Connections_WithMorePages_NextLinkUsesPlatformHostname()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);

        var response = await client.GetAsync($"{ConnectionsRoute}?party={Verdiq}&direction=from&pageSize=1", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Single(result.Items);

        var next = result.Links.Next;
        Assert.NotNull(next);
        Assert.StartsWith($"https://platform.{PlatformHostname}/{ConnectionsRoute}?", next);
        Assert.True(Uri.TryCreate(next, UriKind.Absolute, out _), $"Expected an absolute URL but got {next}");
        Assert.Contains("pageSize=1", next);
        Assert.Contains("pageNo=1", next);
    }

    [Fact]
    public async Task Connections_TypeIdOutsideArea_Returns400()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);

        var response = await client.GetAsync(
            $"{ConnectionsRoute}?party={Verdiq}&direction=from&typeId={ActivityTypeConstants.RequestCreated.Id}",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// A lookup on the to field ignores the caller's own to filter, but never the party
    /// anchor: Verdiq's outgoing counterparts appear, while Verdiq itself (the to side of the
    /// Nordis assignment) must not.
    /// </summary>
    [Fact]
    public async Task Connections_FilterToLookup_KeepsPartyAnchor()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);

        var response = await client.GetAsync(
            $"{ConnectionsRoute}/filter/to?party={Verdiq}&direction=from&to={Paula}",
            TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogFilterValueDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, v => v.Id == Paula);
        Assert.DoesNotContain(result.Items, v => v.Id == Verdiq);
    }

    [Fact]
    public async Task Maskinporten_DirectionFrom_WithSuppliersScope_Returns200()
    {
        var client = CreateClient(Nordis, AuthzConstants.SCOPE_ENDUSER_MASKINPORTENSUPPLIERS_READ);

        var response = await client.GetAsync($"{MaskinportenRoute}?party={Nordis}&direction=from", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, e => e.ToId == Orsta);
    }

    /// <summary>
    /// The received direction requires the consumer read scope, exactly like the neighboring
    /// consumers endpoints — the supplier scope alone must not unlock it.
    /// </summary>
    [Fact]
    public async Task Maskinporten_DirectionTo_WithSuppliersScope_Returns403()
    {
        var client = CreateClient(Orsta, AuthzConstants.SCOPE_ENDUSER_MASKINPORTENSUPPLIERS_READ);

        var response = await client.GetAsync($"{MaskinportenRoute}?party={Orsta}&direction=to", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Maskinporten_DirectionTo_WithConsumersScope_Returns200()
    {
        var client = CreateClient(Orsta, AuthzConstants.SCOPE_ENDUSER_MASKINPORTENCONSUMERS_READ);

        var response = await client.GetAsync($"{MaskinportenRoute}?party={Orsta}&direction=to", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, e => e.FromId == Nordis);
    }

    /// <summary>
    /// The request route serves only request events, even though the same pair also has an
    /// Agent assignment, and is guarded by the requests read scope.
    /// </summary>
    [Fact]
    public async Task Request_DirectionFrom_WithRequestsReadScope_ReturnsOnlyRequestEvents()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}?party={Verdiq}&direction=from", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, e => Assert.Equal(ActivityLogType.Request, e.Type));
        Assert.Contains(result.Items, e => e.ToId == Paula);
    }

    [Fact]
    public async Task Request_DirectionTo_WithRequestsReadScope_ReturnsReceivedRequestEvents()
    {
        var client = CreateClient(Paula, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}?party={Paula}&direction=to", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, e => e.Type == ActivityLogType.Request && e.FromId == Verdiq);
        Assert.All(result.Items, e => Assert.Equal(ActivityLogType.Request, e.Type));
    }

    /// <summary>
    /// The entry text names every party in the third person, so the same event reads the
    /// same whichever side of the relation asks for it.
    /// </summary>
    [Fact]
    public async Task Request_Text_IsTheSameFromEitherDirection()
    {
        var sender = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);
        var recipient = CreateClient(Paula, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var fromBody = await sender.GetStringAsync($"{RequestRoute}?party={Verdiq}&direction=from&enrich=true", TestContext.Current.CancellationToken);
        var toBody = await recipient.GetStringAsync($"{RequestRoute}?party={Paula}&direction=to&enrich=true", TestContext.Current.CancellationToken);

        var fromSide = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(fromBody, JsonOpts);
        var toSide = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(toBody, JsonOpts);
        Assert.NotNull(fromSide);
        Assert.NotNull(toSide);

        var shared = fromSide.Items.Join(toSide.Items, e => e.Id, e => e.Id, (from, to) => (from, to)).ToList();
        Assert.NotEmpty(shared);
        Assert.All(shared, pair =>
        {
            Assert.False(string.IsNullOrWhiteSpace(pair.from.Text));
            Assert.Equal(pair.from.Text, pair.to.Text);
        });
    }

    [Fact]
    public async Task Request_Text_FollowsAcceptLanguage()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);
        client.DefaultRequestHeaders.Add("Accept-Language", "en");

        var response = await client.GetAsync($"{RequestRoute}?party={Verdiq}&direction=from&enrich=true", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, e => Assert.Contains("request", e.Text));
    }

    [Fact]
    public async Task Request_WithoutEnrich_HasNoTextOrObjectNames()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}?party={Verdiq}&direction=from", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, e =>
        {
            Assert.Null(e.Text);
            Assert.Null(e.PackageName);
            Assert.Null(e.ResourceName);
        });
    }

    /// <summary>
    /// The connections scopes must not unlock the request area.
    /// </summary>
    [Fact]
    public async Task Request_WithConnectionsScopeOnly_Returns403()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);

        var response = await client.GetAsync($"{RequestRoute}?party={Verdiq}&direction=from", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Request_MissingDirection_Returns400()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}?party={Verdiq}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// Connections catalog entries are outside the request area, mirroring the reverse check
    /// on the connections route.
    /// </summary>
    [Fact]
    public async Task Request_TypeIdOutsideArea_Returns400()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync(
            $"{RequestRoute}?party={Verdiq}&direction=from&typeId={ActivityTypeConstants.AssignmentCreated.Id}",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// Role is a connections-only filter field and is rejected on the request area.
    /// </summary>
    [Fact]
    public async Task Request_FilterRoleLookup_Returns400()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}/filter/role?party={Verdiq}&direction=from", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Request_FilterToLookup_ReturnsRequestCounterparts()
    {
        var client = CreateClient(Verdiq, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}/filter/to?party={Verdiq}&direction=from", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogFilterValueDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, v => v.Id == Paula);
    }

    /// <summary>
    /// An access manager for a person may read the activity of the requests the person received
    /// (direction=to), the opposite of the connections area, where it may read what the person gave.
    /// </summary>
    [Fact]
    public async Task Request_AccessManagerForPerson_DirectionTo_ReturnsReceivedRequestEvents()
    {
        var client = CreateClient(AccessManagerForPerson, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}?party={Paula}&direction=to", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, e => e.Type == ActivityLogType.Request && e.FromId == Verdiq);
    }

    /// <summary>
    /// An access manager for a person may not read the activity of the requests the person sent,
    /// nor its filter values, however the direction is spelled or repeated.
    /// </summary>
    [Theory]
    [InlineData("?direction=from")]
    [InlineData("?direction=1")]
    [InlineData("?direction=from&direction=to")]
    [InlineData("?direction=to&direction=from")]
    [InlineData("/filter/to?direction=from")]
    [InlineData("/filter/from?direction=from")]
    public async Task Request_AccessManagerForPerson_SentDirection_Returns403(string pathAndQuery)
    {
        var client = CreateClient(AccessManagerForPerson, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}{pathAndQuery}&party={Paula}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// The bound model ignores a prefixed direction, so query.direction=from cannot turn an allowed
    /// direction=to into the sent log: the response holds the received request.
    /// </summary>
    [Fact]
    public async Task Request_AccessManagerForPerson_PrefixedDirectionFrom_IsIgnored()
    {
        var client = CreateClient(AccessManagerForPerson, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}?party={Paula}&direction=to&query.direction=from", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, e => e.Type == ActivityLogType.Request && e.FromId == Verdiq);
    }

    [Fact]
    public async Task Request_Self_PersonDirectionFrom_Returns200()
    {
        var client = CreateClient(Paula, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}?party={Paula}&direction=from", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Request_AccessManagerForOrganization_DirectionFrom_Returns200()
    {
        var client = CreateClient(AccessManagerForPerson, AuthzConstants.SCOPE_ENDUSER_REQUESTS_READ);

        var response = await client.GetAsync($"{RequestRoute}?party={Verdiq}&direction=from", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        var result = JsonSerializer.Deserialize<PaginatedResult<ActivityLogDto>>(body, JsonOpts);
        Assert.NotNull(result);
        Assert.Contains(result.Items, e => e.ToId == Paula);
    }

    /// <summary>
    /// The request area offers the ApprovedWithAdjustments catalog entries, with the status as a plain string.
    /// </summary>
    [Fact]
    public async Task Request_Types_IncludeApprovedWithAdjustmentsEntriesWithStringStatus()
    {
        var client = Fixture.Server.CreateClient();

        var response = await client.GetAsync($"{RequestRoute}/types", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Body: {body}");

        using var doc = JsonDocument.Parse(body);
        var approvedWithAdjustmentsIds = doc.RootElement.EnumerateArray()
            .Where(t => t.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String && status.GetString() == "ApprovedWithAdjustments")
            .Select(t => t.GetProperty("id").GetGuid())
            .ToList();

        Assert.Contains(ActivityTypeConstants.RequestPackageUpdatedApprovedWithAdjustments.Id, approvedWithAdjustmentsIds);
        Assert.Contains(ActivityTypeConstants.RequestResourceUpdatedApprovedWithAdjustments.Id, approvedWithAdjustmentsIds);
    }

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
}

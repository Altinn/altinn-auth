using System.Net;
using System.Text;
using Altinn.Authorization.Api.Contracts.Authorization;
using Altinn.Authorization.Tests.Util;
using Altinn.Authorization.Xacml.Constants;
using Altinn.Platform.Authorization.Clients;
using Altinn.Platform.Authorization.Configuration;
using Altinn.Platform.Authorization.Models.AccessManagement;
using Altinn.Platform.Authorization.Services.Implementation;
using Altinn.Platform.Authorization.Services.Interfaces;
using Altinn.Platform.Register.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;
using Moq;

namespace Altinn.Authorization.Tests.Unit;

/// <summary>
/// Runs the wrapper against a stubbed Access Management response. The parties API reads authorized parties from the
/// end user endpoint, which answers with a paginated result and has no route for a single party, and delegation
/// changes are cached per input.
/// </summary>
[UnitTest]
public sealed class AccessManagementWrapperTest
{
    private const string Endpoint = "http://localhost/accessmanagement/api/v1/";
    private const string Token = "end-user-token";

    private const int MainUnitPartyId = 50000001;
    private const int SubunitPartyId = 50000002;
    private static readonly Guid MainUnitUuid = Guid.Parse("0195f2a8-0000-7000-8000-000000000001");
    private static readonly Guid SubunitUuid = Guid.Parse("0195f2a8-0000-7000-8000-000000000002");

    private readonly HybridCache _cache = TestSetupUtil.CreateHybridCache();
    private readonly Mock<IRegisterService> _register = new();

    [Fact]
    public async Task GetAuthorizedParties_CallsEnduserEndpoint_WithFlagsAndTheUsersToken()
    {
        RecordingHandler handler = new(HttpStatusCode.OK, Page(Organization(MainUnitPartyId, MainUnitUuid)));

        await CreateWrapper(handler).GetAuthorizedParties(TestContext.Current.CancellationToken);

        HttpRequestMessage request = Assert.Single(handler.Requests);
        Assert.Equal("/accessmanagement/api/v1/enduser/authorizedparties", request.RequestUri.AbsolutePath);
        Assert.Equal(
            "?includeRoles=false&includeAccessPackages=false&includeResources=false&includeInstances=false&includePartiesViaKeyRoles=true&includeSubParties=true&includeInactiveParties=true",
            request.RequestUri.Query);
        Assert.Equal($"Bearer {Token}", request.Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task GetAuthorizedParties_ReadsThePartiesFromItems()
    {
        string subunit = Organization(SubunitPartyId, SubunitUuid);
        RecordingHandler handler = new(HttpStatusCode.OK, Page(Organization(MainUnitPartyId, MainUnitUuid, subunits: subunit), Person(50000003)));

        List<AuthorizedPartyDto> parties = (await CreateWrapper(handler).GetAuthorizedParties(TestContext.Current.CancellationToken)).ToList();

        Assert.Equal(2, parties.Count);
        AuthorizedPartyDto mainUnit = parties[0];
        Assert.Equal(MainUnitPartyId, mainUnit.PartyId);
        Assert.Equal(MainUnitUuid, mainUnit.PartyUuid);
        Assert.Equal(AuthorizedPartyType.Organization, mainUnit.Type);
        Assert.Equal($"9{MainUnitPartyId}", mainUnit.OrganizationNumber);
        Assert.Equal(SubunitPartyId, Assert.Single(mainUnit.Subunits).PartyId);
        Assert.Equal(AuthorizedPartyType.Person, parties[1].Type);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"links":{"next":null}}""")]
    public async Task GetAuthorizedParties_NoResult_Throws(string body)
    {
        // An empty list would read as "the user can represent no one".
        RecordingHandler handler = new(HttpStatusCode.OK, body);

        await Assert.ThrowsAsync<HttpRequestException>(() => CreateWrapper(handler).GetAuthorizedParties(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetAuthorizedParties_NotSuccess_ThrowsWithTheStatusCode(HttpStatusCode statusCode)
    {
        RecordingHandler handler = new(statusCode, string.Empty);

        HttpRequestException exception = await Assert.ThrowsAsync<HttpRequestException>(() => CreateWrapper(handler).GetAuthorizedParties(TestContext.Current.CancellationToken));

        Assert.Equal(statusCode, exception.StatusCode);
    }

    [Fact]
    public async Task GetAuthorizedParty_FiltersOnThePartyUuidFromRegister()
    {
        SetUpRegister(MainUnitPartyId, MainUnitUuid);
        RecordingHandler handler = new(HttpStatusCode.OK, Page(Organization(MainUnitPartyId, MainUnitUuid)));

        await CreateWrapper(handler).GetAuthorizedParty(MainUnitPartyId, TestContext.Current.CancellationToken);

        HttpRequestMessage request = Assert.Single(handler.Requests);
        Assert.Equal("/accessmanagement/api/v1/enduser/authorizedparties", request.RequestUri.AbsolutePath);
        Assert.EndsWith($"&partyFilter={MainUnitUuid}", request.RequestUri.Query);
    }

    [Fact]
    public async Task GetAuthorizedParty_PartyTheUserHasAccessTo_ReturnsIt()
    {
        SetUpRegister(MainUnitPartyId, MainUnitUuid);
        RecordingHandler handler = new(HttpStatusCode.OK, Page(Organization(MainUnitPartyId, MainUnitUuid)));

        AuthorizedPartyDto party = await CreateWrapper(handler).GetAuthorizedParty(MainUnitPartyId, TestContext.Current.CancellationToken);

        Assert.Equal(MainUnitPartyId, party?.PartyId);
    }

    [Fact]
    public async Task GetAuthorizedParty_Subunit_ReturnsTheSubunitFromUnderItsMainUnit()
    {
        // A filter on a subunit answers with its main unit, which holds the subunit.
        SetUpRegister(SubunitPartyId, SubunitUuid);
        string subunit = Organization(SubunitPartyId, SubunitUuid);
        RecordingHandler handler = new(HttpStatusCode.OK, Page(Organization(MainUnitPartyId, MainUnitUuid, onlyHierarchyElement: true, subunits: subunit)));

        AuthorizedPartyDto party = await CreateWrapper(handler).GetAuthorizedParty(SubunitPartyId, TestContext.Current.CancellationToken);

        Assert.Equal(SubunitPartyId, party?.PartyId);
    }

    [Fact]
    public async Task GetAuthorizedParty_MainUnitOnlyAsHierarchyElement_ReturnsNull()
    {
        // The user has access to a subunit only, so the main unit is in the answer without access of its own.
        SetUpRegister(MainUnitPartyId, MainUnitUuid);
        string subunit = Organization(SubunitPartyId, SubunitUuid);
        RecordingHandler handler = new(HttpStatusCode.OK, Page(Organization(MainUnitPartyId, MainUnitUuid, onlyHierarchyElement: true, subunits: subunit)));

        AuthorizedPartyDto party = await CreateWrapper(handler).GetAuthorizedParty(MainUnitPartyId, TestContext.Current.CancellationToken);

        Assert.Null(party);
    }

    [Fact]
    public async Task GetAuthorizedParty_NotAnAuthorizedParty_ReturnsNull()
    {
        SetUpRegister(MainUnitPartyId, MainUnitUuid);
        RecordingHandler handler = new(HttpStatusCode.OK, Page());

        AuthorizedPartyDto party = await CreateWrapper(handler).GetAuthorizedParty(MainUnitPartyId, TestContext.Current.CancellationToken);

        Assert.Null(party);
    }

    [Fact]
    public async Task GetAuthorizedParty_UnknownInRegister_ReturnsNullWithoutCallingAccessManagement()
    {
        _register.Setup(r => r.GetParty(MainUnitPartyId, It.IsAny<CancellationToken>())).ReturnsAsync((Party)null);
        RecordingHandler handler = new(HttpStatusCode.OK, Page());

        AuthorizedPartyDto party = await CreateWrapper(handler).GetAuthorizedParty(MainUnitPartyId, TestContext.Current.CancellationToken);

        Assert.Null(party);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetAuthorizedParty_Forbidden_ThrowsWith403()
    {
        SetUpRegister(MainUnitPartyId, MainUnitUuid);
        RecordingHandler handler = new(HttpStatusCode.Forbidden, string.Empty);

        HttpRequestException exception = await Assert.ThrowsAsync<HttpRequestException>(() => CreateWrapper(handler).GetAuthorizedParty(MainUnitPartyId, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.Forbidden, exception.StatusCode);
    }

    /// <summary>
    /// Test case: The delegation changes for one app are asked for twice, then for another app.
    /// Expected: The second read is served from the cache; the other app has its own entry and makes its own call.
    /// </summary>
    [Fact]
    public async Task GetAllDelegationChanges_SameInputTwice_CallsAccessManagementOncePerInput()
    {
        // Arrange
        RecordingHandler handler = new(HttpStatusCode.OK, "[]");
        AccessManagementWrapper wrapper = CreateWrapper(handler);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        // Act
        await wrapper.GetAllDelegationChanges(cancellationToken, ForApp("app1"));
        await wrapper.GetAllDelegationChanges(cancellationToken, ForApp("app1"));
        await wrapper.GetAllDelegationChanges(cancellationToken, ForApp("app2"));

        // Assert
        handler.Requests.Should().HaveCount(2);
    }

    private static Action<DelegationChangeInputDto> ForApp(string app) => input =>
    {
        input.Subject = new(AltinnXacmlConstants.MatchAttributeIdentifiers.UserAttribute, "20001337");
        input.Party = new(AltinnXacmlConstants.MatchAttributeIdentifiers.PartyAttribute, "50001337");
        input.Resource =
        [
            new(AltinnXacmlConstants.MatchAttributeIdentifiers.OrgAttribute, "ttd"),
            new(AltinnXacmlConstants.MatchAttributeIdentifiers.AppAttribute, app),
        ];
    };

    private void SetUpRegister(int partyId, Guid partyUuid) =>
        _register
            .Setup(r => r.GetParty(partyId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Party { PartyId = partyId, PartyUuid = partyUuid });

    private AccessManagementWrapper CreateWrapper(RecordingHandler handler)
    {
        DefaultHttpContext httpContext = new();
        httpContext.Request.Headers.Authorization = $"Bearer {Token}";

        return new AccessManagementWrapper(
            Options.Create(new GeneralSettings { RuntimeCookieName = "AltinnStudioRuntime" }),
            new AccessManagementClient(new HttpClient(handler), Options.Create(new PlatformSettings { ApiAccessManagementEndpoint = Endpoint })),
            new HttpContextAccessor { HttpContext = httpContext },
            _cache,
            _register.Object);
    }

    /// <summary>
    /// The body of the end user endpoint: a paginated result with all parties in one page.
    /// </summary>
    private static string Page(params string[] parties) =>
        $$"""{"links":{"next":null},"items":[{{string.Join(",", parties)}}]}""";

    private static string Organization(int partyId, Guid partyUuid, bool onlyHierarchyElement = false, params string[] subunits) =>
        $$"""
        {
          "partyUuid": "{{partyUuid}}",
          "name": "Example AS",
          "organizationNumber": "9{{partyId}}",
          "parentId": null,
          "partyId": {{partyId}},
          "type": "Organization",
          "unitType": "AS",
          "isDeleted": false,
          "onlyHierarchyElementWithNoAccess": {{(onlyHierarchyElement ? "true" : "false")}},
          "authorizedAccessPackages": [],
          "authorizedResources": [],
          "authorizedRoles": [],
          "authorizedInstances": [],
          "subunits": [{{string.Join(",", subunits)}}]
        }
        """;

    private static string Person(int partyId) =>
        $$"""
        {
          "partyUuid": "{{Guid.CreateVersion7()}}",
          "name": "Example Person",
          "personId": "01017012345",
          "dateOfBirth": "1970-01-01",
          "partyId": {{partyId}},
          "type": "Person",
          "isDeleted": false,
          "onlyHierarchyElementWithNoAccess": false,
          "subunits": []
        }
        """;

    /// <summary>
    /// Answers every request with the same response, and keeps the requests it was sent.
    /// </summary>
    private sealed class RecordingHandler(HttpStatusCode statusCode, string body) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}

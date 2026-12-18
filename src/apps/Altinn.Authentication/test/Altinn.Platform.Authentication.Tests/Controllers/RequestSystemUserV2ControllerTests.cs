using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading.Tasks;
using Altinn.Common.AccessToken.Services;
using Altinn.Platform.Authentication.Clients.Interfaces;
using Altinn.Platform.Authentication.Configuration;
using Altinn.Platform.Authentication.Core.Models.AccessPackages;
using Altinn.Platform.Authentication.Core.Models.SystemUsers.V2;
using Altinn.Platform.Authentication.Services.Interfaces;
using Altinn.Platform.Authentication.Tests.Fakes;
using Altinn.Platform.Authentication.Tests.Mocks;
using Altinn.Platform.Authentication.Tests.RepositoryDataAccess;
using Altinn.Platform.Authentication.Tests.Utils;
using AltinnCore.Authentication.JwtCookie;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Altinn.Platform.Authentication.Tests.Controllers;

#nullable enable

/// <summary>
/// Tests for the scaffold of version 2 of the vendor API for system user requests (#5228),
/// with the feature flag on.
/// </summary>
public class RequestSystemUserV2ControllerTests(
    DbFixture dbFixture,
    WebApplicationFixture webApplicationFixture)
    : WebApplicationTests(dbFixture, webApplicationFixture)
{
    private const string BaseRoute = "/authentication/api/v2/systemuser/request";

    protected override void ConfigureHost(IWebHostBuilder builder)
    {
        builder.UseSetting($"FeatureManagement:{FeatureFlags.SystemUserRequestV2}", "true");
        base.ConfigureHost(builder);
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);
        RequestSystemUserV2TestSetup.ConfigureServices(services);
    }

    protected override ValueTask InitializeAsync()
    {
        // Token validation depends on the current time.
        TimeProvider.SetUtcNow(DateTimeOffset.UtcNow);
        return base.InitializeAsync();
    }

    [Fact]
    public async Task CreateRequest_ValidBody_ReturnsNotImplemented()
    {
        HttpClient client = CreateClient();
        RequestSystemUserV2TestSetup.AddToken(client, RequestSystemUserV2TestSetup.WriteScope);

        HttpResponseMessage response = await client.PostAsJsonAsync($"{BaseRoute}/vendor", RequestSystemUserV2TestSetup.ValidRequest());

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    [Fact]
    public async Task CreateRequest_RightsInV2Form_AreAccepted()
    {
        HttpClient client = CreateClient();
        RequestSystemUserV2TestSetup.AddToken(client, RequestSystemUserV2TestSetup.WriteScope);
        string body = """
            {
              "systemId": "991825827_the_matrix",
              "partyOrgNo": "910493353",
              "vendorLocked": true,
              "rights": [ { "resource": "ske-krav-og-betalinger" } ],
              "clientAccessSets": {
                "regnskapsforer": {
                  "name": { "nb": "Regnskap", "nn": "Rekneskap", "en": "Accounting" },
                  "rights": [ { "resource": "nav_sykepenger_sykmelding" } ]
                }
              }
            }
            """;

        HttpResponseMessage response = await client.PostAsync($"{BaseRoute}/vendor", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    [Fact]
    public async Task CreateRequest_RightsInV1Form_ReturnsBadRequest()
    {
        HttpClient client = CreateClient();
        RequestSystemUserV2TestSetup.AddToken(client, RequestSystemUserV2TestSetup.WriteScope);
        string body = """
            {
              "systemId": "991825827_the_matrix",
              "partyOrgNo": "910493353",
              "vendorLocked": true,
              "rights": [ { "resource": [ { "id": "urn:altinn:resource", "value": "ske-krav-og-betalinger" } ] } ]
            }
            """;

        HttpResponseMessage response = await client.PostAsync($"{BaseRoute}/vendor", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateRequest_WithoutVendorLocked_ReturnsBadRequest()
    {
        HttpClient client = CreateClient();
        RequestSystemUserV2TestSetup.AddToken(client, RequestSystemUserV2TestSetup.WriteScope);
        string body = """
            {
              "systemId": "991825827_the_matrix",
              "partyOrgNo": "910493353"
            }
            """;

        HttpResponseMessage response = await client.PostAsync($"{BaseRoute}/vendor", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string content = await response.Content.ReadAsStringAsync();
        Assert.Contains("vendorLocked", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateRequest_BearerTokenWithMalformedCookie_UsesBearerToken()
    {
        // The bearer token authenticates the request. A cookie that is not a JWT must not be parsed.
        HttpClient client = CreateClient();
        RequestSystemUserV2TestSetup.AddToken(client, RequestSystemUserV2TestSetup.WriteScope);
        client.DefaultRequestHeaders.Add("Cookie", "AltinnStudioRuntime=not-a-jwt");

        HttpResponseMessage response = await client.PostAsJsonAsync($"{BaseRoute}/vendor", RequestSystemUserV2TestSetup.ValidRequest());

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    [Fact]
    public async Task CreateRequest_WithReadScope_ReturnsForbidden()
    {
        HttpClient client = CreateClient();
        RequestSystemUserV2TestSetup.AddToken(client, RequestSystemUserV2TestSetup.ReadScope);

        HttpResponseMessage response = await client.PostAsJsonAsync($"{BaseRoute}/vendor", RequestSystemUserV2TestSetup.ValidRequest());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateRequest_WithoutToken_ReturnsUnauthorized()
    {
        HttpClient client = CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync($"{BaseRoute}/vendor", RequestSystemUserV2TestSetup.ValidRequest());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ReadRoutes))]
    public async Task ReadRoutes_WithReadScope_ReturnNotImplemented(string route)
    {
        HttpClient client = CreateClient();
        RequestSystemUserV2TestSetup.AddToken(client, RequestSystemUserV2TestSetup.ReadScope);

        HttpResponseMessage response = await client.GetAsync($"{BaseRoute}/{route}");

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ReadRoutes))]
    public async Task ReadRoutes_WithWriteScope_ReturnForbidden(string route)
    {
        HttpClient client = CreateClient();
        RequestSystemUserV2TestSetup.AddToken(client, RequestSystemUserV2TestSetup.WriteScope);

        HttpResponseMessage response = await client.GetAsync($"{BaseRoute}/{route}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SwaggerV2_HasOnlyV2Routes()
    {
        HttpClient client = CreateClient();

        string swagger = await client.GetStringAsync("/authentication/swagger/v2/swagger.json");

        Assert.Contains("/authentication/api/v2/systemuser/request/vendor", swagger);
        Assert.Contains("\"501\"", swagger);
        Assert.DoesNotContain("/authentication/api/v1/", swagger);
    }

    [Fact]
    public async Task SwaggerV1_HasNoV2Routes()
    {
        HttpClient client = CreateClient();

        string swagger = await client.GetStringAsync("/authentication/swagger/v1/swagger.json");

        Assert.Contains("/authentication/api/v1/systemuser/request/vendor", swagger);
        Assert.DoesNotContain("/authentication/api/v2/", swagger);
    }

    public static TheoryData<string> ReadRoutes() => new()
    {
        $"vendor/{Guid.NewGuid()}",
        "vendor/byexternalref/991825827_the_matrix/910493353/external",
        "vendor/bysystem/991825827_the_matrix",
    };
}

/// <summary>
/// Tests for version 2 of the vendor API for system user requests (#5228), with the feature flag off.
/// </summary>
public class RequestSystemUserV2ControllerFeatureOffTests(
    DbFixture dbFixture,
    WebApplicationFixture webApplicationFixture)
    : WebApplicationTests(dbFixture, webApplicationFixture)
{
    private const string BaseRoute = "/authentication/api/v2/systemuser/request";

    protected override void ConfigureHost(IWebHostBuilder builder)
    {
        builder.UseSetting($"FeatureManagement:{FeatureFlags.SystemUserRequestV2}", "false");
        base.ConfigureHost(builder);
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);
        RequestSystemUserV2TestSetup.ConfigureServices(services);
    }

    protected override ValueTask InitializeAsync()
    {
        TimeProvider.SetUtcNow(DateTimeOffset.UtcNow);
        return base.InitializeAsync();
    }

    [Fact]
    public async Task CreateRequest_FeatureOff_ReturnsNotFound()
    {
        HttpClient client = CreateClient();
        RequestSystemUserV2TestSetup.AddToken(client, RequestSystemUserV2TestSetup.WriteScope);

        HttpResponseMessage response = await client.PostAsJsonAsync($"{BaseRoute}/vendor", RequestSystemUserV2TestSetup.ValidRequest());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetRequest_FeatureOff_ReturnsNotFound()
    {
        HttpClient client = CreateClient();
        RequestSystemUserV2TestSetup.AddToken(client, RequestSystemUserV2TestSetup.ReadScope);

        HttpResponseMessage response = await client.GetAsync($"{BaseRoute}/vendor/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

/// <summary>
/// Shared setup for the v2 request tests.
/// </summary>
internal static class RequestSystemUserV2TestSetup
{
    public const string WriteScope = "altinn:authentication/systemuser.request.write";

    public const string ReadScope = "altinn:authentication/systemuser.request.read";

    public static void ConfigureServices(IServiceCollection services)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddJsonFile(GetConfigPath())
            .AddInMemoryCollection(new Dictionary<string, string?> { { "GeneralSettings:DefaultOidcProvider", "altinn" } })
            .Build();

        services.Configure<GeneralSettings>(configuration.GetSection("GeneralSettings"));
        services.AddSingleton<ISigningKeysRetriever, SigningKeysRetrieverStub>();
        services.AddSingleton<IJwtSigningCertificateProvider, JwtSigningCertificateProviderStub>();
        services.AddSingleton<IPostConfigureOptions<JwtCookieOptions>, JwtCookiePostConfigureOptionsStub>();
        services.AddSingleton<IPublicSigningKeyProvider, SigningKeyResolverStub>();
        services.AddSingleton<IOidcProvider, OidcProviderServiceMock>();
    }

    public static string GetConfigPath()
    {
        string? unitTestFolder = Path.GetDirectoryName(new Uri(typeof(RequestSystemUserV2TestSetup).Assembly.Location).LocalPath);
        return Path.Combine(unitTestFolder!, "../../../appsettings.test.json");
    }

    public static void AddToken(HttpClient client, string scope)
    {
        string token = PrincipalUtil.GetOrgToken("digdir", "991825827", scope, ["altinn", "digdir"]);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
    }

    public static CreateRequestSystemUserV2 ValidRequest() => new()
    {
        SystemId = "991825827_the_matrix",
        PartyOrgNo = "910493353",
        ExternalRef = "external",
        VendorLocked = true,
        AccessPackages = [new AccessPackage { Urn = "urn:altinn:accesspackage:skattnaering" }],
        Rights = [new ResourceRightV2 { Resource = "ske-krav-og-betalinger" }],
        ClientAccessSets = new Dictionary<string, ClientAccessSetV2>
        {
            ["regnskapsforer"] = new ClientAccessSetV2
            {
                Name = new LocalizedNameV2 { Nb = "Regnskap", Nn = "Rekneskap", En = "Accounting" },
                AccessPackages = [new AccessPackage { Urn = "urn:altinn:accesspackage:regnskapsforer-lonn" }],
            },
        },
    };
}

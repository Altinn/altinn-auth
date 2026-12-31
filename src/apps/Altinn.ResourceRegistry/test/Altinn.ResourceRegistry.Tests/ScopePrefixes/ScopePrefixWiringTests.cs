using System.Net;
using System.Net.Http;
using System.Text;
using Altinn.Authorization.Integration.Samarbeidsportalen;
using Altinn.ResourceRegistry.TestUtils;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Altinn.ResourceRegistry.Tests.ScopePrefixes;

/// <summary>
/// Checks that the host wires the real client, its settings and the validator together. The other
/// scope prefix tests either build the client by hand or replace it, so a wrong configuration
/// section name or registration would otherwise go unnoticed.
/// </summary>
public class ScopePrefixWiringTests(DbFixture dbFixture, WebApplicationFixture webApplicationFixture)
    : WebApplicationTests(dbFixture, webApplicationFixture)
{
    // Set the same way values.yaml does: SamarbeidsportalenSettings__PrefixEndpoint
    private const string Endpoint = "https://prefix-api.example.test/api/v1/prefix/all";

    private readonly RecordingHandler _handler = new();

    protected override void ConfigureTestConfiguration(IConfigurationBuilder builder)
    {
        builder.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SamarbeidsportalenSettings:PrefixEndpoint"] = Endpoint,
        });
    }

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        // Replace only the network below the real client, so no request leaves the test. The name is
        // the library's internal SamarbeidsportalenClient.HttpClientName; if it changes, the fetch test fails.
        services.AddHttpClient("Samarbeidsportalen")
            .ConfigurePrimaryHttpMessageHandler(() => _handler);

        base.ConfigureTestServices(services);
    }

    [Fact]
    public void Settings_AreBoundFromConfiguration()
    {
        var options = Services.GetRequiredService<IOptions<SamarbeidsportalenOptions>>().Value;

        Assert.Equal(new Uri(Endpoint), options.PrefixEndpoint);
    }

    [Fact]
    public void RealClientAndValidator_AreRegistered()
    {
        // the implementations are internal to the library, so check where they come from
        var library = typeof(ISamarbeidsportalenClient).Assembly;
        Assert.Same(library, Services.GetRequiredService<ISamarbeidsportalenClient>().GetType().Assembly);

        // singleton, so every request shares the cached prefix list
        var validator = Services.GetRequiredService<IScopePrefixValidator>();
        Assert.Same(library, validator.GetType().Assembly);
        Assert.Same(validator, Services.GetRequiredService<IScopePrefixValidator>());
    }

    [Fact]
    public async Task Validator_FetchesFromConfiguredEndpoint_ThroughRealClient()
    {
        var validator = Services.GetRequiredService<IScopePrefixValidator>();

        var unowned = await validator.GetUnownedScopes("974761076", ["skd:scope", "altinn:scope"], TestContext.Current.CancellationToken);

        Assert.Equal(["altinn:scope"], unowned);
        Assert.Equal(Endpoint, Assert.Single(_handler.RequestUris));
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private const string Body = """
            [
              { "prefix": "skd", "owner_orgno": "974761076", "active": true },
              { "prefix": "altinn", "owner_orgno": "991825827", "active": true }
            ]
            """;

        public List<string> RequestUris { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (RequestUris)
            {
                RequestUris.Add(request.RequestUri!.ToString());
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Body, Encoding.UTF8, "application/json"),
            });
        }
    }
}

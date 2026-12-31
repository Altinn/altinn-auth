using System.Net;
using Altinn.ApiClients.Maskinporten.Interfaces;
using Altinn.ApiClients.Maskinporten.Models;
using Altinn.Platform.Authorization.Clients;
using Altinn.Platform.Authorization.Configuration;
using Altinn.Platform.Authorization.Services.Implementation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Altinn.Authorization.Tests.Unit;

[UnitTest]
public class OedRoleAssignmentWrapperTest
{
    /// <summary>
    /// All lookups share one HttpClient, and its default headers are not thread-safe. Changing them
    /// during a lookup can break every later one, so the token must be set on the request.
    /// </summary>
    [Fact]
    public async Task GetOedRoleAssignments_SetsTokenOnRequest_LeavesSharedHeadersUnchanged()
    {
        Mock<IMaskinportenService> maskinporten = new();
        maskinporten.SetReturnsDefault(Task.FromResult(new TokenResponse { AccessToken = "token" }));
        RecordingHandler handler = new();
        OedAuthzClient client = new(new HttpClient(handler), Options.Create(new GeneralSettings { OedAuthzApiEndpoint = "http://localhost/" }));
        OedRoleAssignmentWrapper sut = new(
            NullLogger<OedRoleAssignmentWrapper>.Instance,
            client,
            maskinporten.Object,
            Options.Create(new OedAuthzMaskinportenClientSettings()));

        string sharedHeaders = client.Client.DefaultRequestHeaders.ToString();

        await sut.GetOedRoleAssignments("01017012345", "02027012345");

        HttpRequestMessage request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer token", request.Headers.Authorization?.ToString());
        Assert.Equal(sharedHeaders, client.Client.DefaultRequestHeaders.ToString());
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"roleAssignments":[]}""", System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }
}

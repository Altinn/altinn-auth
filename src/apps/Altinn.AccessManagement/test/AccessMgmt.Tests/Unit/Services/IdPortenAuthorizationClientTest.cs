using System.Net;
using Altinn.AccessManagement.Integration.Clients;
using Altinn.AccessManagement.Integration.Configuration;
using Altinn.ApiClients.Maskinporten.Interfaces;
using Altinn.ApiClients.Maskinporten.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace Altinn.AccessManagement.Tests.Unit.Services;

[UnitTest]
public class IdPortenAuthorizationClientTest
{
    [Theory]
    [InlineData("eng", "en")]
    [InlineData("nno", "nn")]
    [InlineData("nob", "nb")]
    [InlineData("xyz", "nb")]
    public async Task GetIdPortenAuthorizations_SendsLocaleAsQueryParameter(string languageCode, string expectedLocale)
    {
        Mock<IMaskinportenService> maskinporten = new();
        maskinporten.SetReturnsDefault(Task.FromResult(new TokenResponse { AccessToken = "token" }));

        var handler = new CapturingHandler();
        var sut = new IdPortenAuthorizationClient(
            new HttpClient(handler),
            Mock.Of<ILogger<IdPortenAuthorizationClient>>(),
            maskinporten.Object,
            Options.Create(new IdPortenAuthorizationMaskinportenClientSettings { IdPortenApiEndpoint = "https://idporten.example.com/" }));

        await sut.GetIdPortenAuthorizations("12345678901", languageCode, TestContext.Current.CancellationToken);

        handler.RequestUri.Should().Be(new Uri($"https://idporten.example.com/api-provider/authorizations?locale={expectedLocale}"));
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public Uri RequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") });
        }
    }
}

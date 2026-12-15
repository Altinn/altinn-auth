using System.Net;
using Altinn.Common.AccessTokenClient.Services;
using Altinn.Platform.Authorization.Configuration;
using Altinn.Platform.Authorization.Exceptions;
using Altinn.Platform.Authorization.Repositories;
using Altinn.Platform.Storage.Interface.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Altinn.Authorization.Tests.Unit;

[UnitTest]
public class InstanceMetadataRepositoryTest
{
    [Fact]
    public async Task GetAuthInfo_SendsPlatformAccessTokenFromAuthorization()
    {
        Mock<IAccessTokenGenerator> accessTokenGenerator = new();
        accessTokenGenerator.Setup(g => g.GenerateAccessToken("platform", "authorization")).Returns("platform-access-token");
        RecordingHandler handler = new();
        InstanceMetadataRepository sut = new(
            NullLogger<InstanceMetadataRepository>.Instance,
            new HttpClient(handler),
            Options.Create(new PlatformSettings { ApiStorageEndpoint = "http://localhost/storage/api/v1/" }),
            accessTokenGenerator.Object);

        AuthInfo authInfo = await sut.GetAuthInfo("50001337/7dd3c208-0062-4ff6-9ed9-e2f1a8d1dd7b");

        Assert.Equal("ttd/app", authInfo.AppId);
        HttpRequestMessage request = Assert.Single(handler.Requests);
        Assert.Equal("http://localhost/storage/api/v1/instances/50001337/7dd3c208-0062-4ff6-9ed9-e2f1a8d1dd7b/process/authinfo", request.RequestUri?.ToString());
        Assert.Equal(["platform-access-token"], request.Headers.GetValues("PlatformAccessToken"));
        Assert.Null(request.Headers.Authorization);
    }

    [Fact]
    public async Task GetAuthInfo_TokenGenerationFails_ThrowsDependencyFailedWithoutCallingStorage()
    {
        Mock<IAccessTokenGenerator> accessTokenGenerator = new();
        accessTokenGenerator.Setup(g => g.GenerateAccessToken("platform", "authorization")).Throws(new AggregateException(new HttpRequestException("token service unavailable")));
        RecordingHandler handler = new();
        InstanceMetadataRepository sut = new(
            NullLogger<InstanceMetadataRepository>.Instance,
            new HttpClient(handler),
            Options.Create(new PlatformSettings { ApiStorageEndpoint = "http://localhost/storage/api/v1/" }),
            accessTokenGenerator.Object);

        DependencyFailedException ex = await Assert.ThrowsAsync<DependencyFailedException>(() => sut.GetAuthInfo("50001337/7dd3c208-0062-4ff6-9ed9-e2f1a8d1dd7b"));

        Assert.Equal("storage", ex.Dependency);
        Assert.IsType<AggregateException>(ex.InnerException);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task GetAuthInfo_TokenGeneratorReturnsNoToken_ThrowsDependencyFailedWithoutCallingStorage(string token)
    {
        Mock<IAccessTokenGenerator> accessTokenGenerator = new();
        accessTokenGenerator.Setup(g => g.GenerateAccessToken("platform", "authorization")).Returns(token);
        RecordingHandler handler = new();
        InstanceMetadataRepository sut = new(
            NullLogger<InstanceMetadataRepository>.Instance,
            new HttpClient(handler),
            Options.Create(new PlatformSettings { ApiStorageEndpoint = "http://localhost/storage/api/v1/" }),
            accessTokenGenerator.Object);

        DependencyFailedException ex = await Assert.ThrowsAsync<DependencyFailedException>(() => sut.GetAuthInfo("50001337/7dd3c208-0062-4ff6-9ed9-e2f1a8d1dd7b"));

        Assert.Equal("storage", ex.Dependency);
        Assert.Null(ex.StatusCode);
        Assert.Empty(handler.Requests);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"appId":"ttd/app"}""", System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }
}

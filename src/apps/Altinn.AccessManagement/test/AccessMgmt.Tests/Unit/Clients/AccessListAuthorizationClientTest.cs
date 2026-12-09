using System.Net;
using Altinn.AccessManagement.Core.Models.AccessList;
using Altinn.AccessManagement.Integration.Clients;
using Altinn.AccessManagement.Integration.Configuration;
using Altinn.Authorization.Api.Contracts.Authorization;
using Altinn.Authorization.Api.Contracts.Register;
using Altinn.Authorization.Api.Contracts.ResourceRegistry;
using Altinn.Common.AccessTokenClient.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace Altinn.AccessManagement.Tests.Unit.Clients;

[UnitTest]
public class AccessListAuthorizationClientTest
{
    [Fact]
    public async Task AuthorizePartyForAccessList_ServiceUnavailable_ThrowsInsteadOfReportingNotAuthorized()
    {
        AccessListAuthorizationClient sut = new(
            Options.Create(new PlatformSettings { ApiAuthorizationEndpoint = "https://authorization.example.com/", JwtCookieName = "AltinnStudioRuntime" }),
            new HttpContextAccessor { HttpContext = new DefaultHttpContext() },
            Mock.Of<ILogger<AuthenticationClient>>(),
            new HttpClient(new StatusCodeHandler(HttpStatusCode.ServiceUnavailable)),
            Mock.Of<IAccessTokenGenerator>());

        AccessListAuthorizationRequest request = new()
        {
            Subject = PartyUrn.PartyUuid.Create(Guid.CreateVersion7()),
            Resource = ResourceIdUrn.ResourceId.Create(ResourceIdentifier.CreateUnchecked("some-resource")),
            Action = ActionUrn.ActionId.Create(ActionIdentifier.CreateUnchecked("read")),
        };

        HttpRequestException exception = await Assert.ThrowsAsync<HttpRequestException>(() => sut.AuthorizePartyForAccessList(request, TestContext.Current.CancellationToken));

        exception.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    private sealed class StatusCodeHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(statusCode));
    }
}

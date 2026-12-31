using System.Security.Claims;
using Altinn.AccessManagement.Api.Enterprise.Controllers;
using Altinn.AccessManagement.Core.Clients.Interfaces;
using Altinn.AccessManagement.Core.Configuration;
using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessManagement.Core.Models;
using Altinn.AccessManagement.Core.Models.Consent;
using Altinn.AccessManagement.Core.Services.Interfaces;
using Altinn.Authorization.ABAC.Xacml.JsonProfile;
using Altinn.Authorization.Api.Contracts.Register;
using Altinn.Common.PEP.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Contracts = Altinn.Authorization.Api.Contracts.Consent;

namespace Altinn.AccessManagement.Tests.Unit.Controllers.Enterprise;

/// <summary>
/// Direct unit tests for <see cref="ConsentController"/>.GetConsentEvents (the consent receiver
/// listing). Covers the branches that run before, and instead of, the happy-path response: the
/// unauthorized guard when the token carries no consumer party, the query-validation branches, and
/// propagation of a problem returned by the service. The full-pipeline auth, paging and tie-breaking
/// are covered by the integration tests.
/// </summary>
[UnitTest]
public class ConsentControllerTest
{
    private const string ConsumerClaim = """{"authority":"iso6523-actorid-upis","ID":"0192:991825827"}""";

    private static ConsentController CreateController(IConsent consent, ClaimsPrincipal user, int pageSize = 100, IPDP pdp = null, IResourceRegistryClient resourceRegistryClient = null)
    {
        var settings = new Mock<IOptionsMonitor<ConsentSettings>>();
        settings.Setup(s => s.CurrentValue).Returns(new ConsentSettings { EventsPageSize = pageSize });

        return new ConsentController(consent, pdp ?? new Mock<IPDP>().Object, settings.Object, resourceRegistryClient ?? new Mock<IResourceRegistryClient>().Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } },
        };
    }

    private static ClaimsPrincipal UserWithConsumer() =>
        new(new ClaimsIdentity(new[] { new Claim("consumer", ConsumerClaim) }, "test"));

    private static ClaimsPrincipal UserWithoutConsumer() => new(new ClaimsIdentity());

    // The validation/problem branches return Altinn's ProblemDetailsActionResult, which exposes no
    // public status. Execute it against a minimal context and read the written response status.
    private static async Task<int> ExecutedStatus(IActionResult result)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        http.Response.Body = new MemoryStream();
        await result.ExecuteResultAsync(new ActionContext(http, new RouteData(), new ActionDescriptor()));
        return http.Response.StatusCode;
    }

    [Fact]
    public async Task GetConsentEvents_NoConsumerClaim_ReturnsUnauthorized()
    {
        var controller = CreateController(new Mock<IConsent>().Object, UserWithoutConsumer());

        var result = await controller.GetConsentEvents(cancellationToken: TestContext.Current.CancellationToken);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task GetConsentEvents_InvalidContinuationToken_ReturnsBadRequest()
    {
        var controller = CreateController(new Mock<IConsent>().Object, UserWithConsumer());

        var result = await controller.GetConsentEvents(continuationToken: "!!!not-base64!!!", cancellationToken: TestContext.Current.CancellationToken);

        (await ExecutedStatus(result)).Should().Be(400);
    }

    [Fact]
    public async Task GetConsentEvents_InvalidEventType_ReturnsBadRequest()
    {
        var controller = CreateController(new Mock<IConsent>().Object, UserWithConsumer());

        var result = await controller.GetConsentEvents(eventTypes: new[] { "not-a-real-event" }, cancellationToken: TestContext.Current.CancellationToken);

        (await ExecutedStatus(result)).Should().Be(400);
    }

    [Fact]
    public async Task GetConsentEvents_ServiceReturnsProblem_PropagatesProblemStatus()
    {
        var consent = new Mock<IConsent>();
        consent
            .Setup(s => s.GetConsentEventsForParty(It.IsAny<ConsentPartyUrn>(), It.IsAny<ConsentEventsQuery>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Problems.ConsentNotFound);

        var controller = CreateController(consent.Object, UserWithConsumer());

        var result = await controller.GetConsentEvents(cancellationToken: TestContext.Current.CancellationToken);

        (await ExecutedStatus(result)).Should().Be((int)Problems.ConsentNotFound.StatusCode);
    }

    [Fact]
    public async Task CreateRequest_OrgScope_PdpDenies_ReturnsForbidWithoutLookingUpResource()
    {
        // The PDP check runs before the ownership check. A resource that does not exist has no policy,
        // so the PDP refuses it, and the Resource Registry client (which throws on its 404) is never called.
        var pdp = new Mock<IPDP>();
        pdp.Setup(p => p.GetDecisionForRequest(It.IsAny<XacmlJsonRequestRoot>()))
            .ReturnsAsync(new XacmlJsonResponse { Response = [new XacmlJsonResult { Decision = "Deny" }] });

        var resourceRegistry = new Mock<IResourceRegistryClient>();
        resourceRegistry
            .Setup(r => r.GetResource(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Not found", null, System.Net.HttpStatusCode.NotFound));

        var consent = new Mock<IConsent>();
        var controller = CreateController(consent.Object, UserWithConsumerAndScope("altinn:consentrequests.org"), pdp: pdp.Object, resourceRegistryClient: resourceRegistry.Object);

        var result = await controller.CreateRequest(ConsentRequestFor("finnes_ikke"), TestContext.Current.CancellationToken);

        Assert.IsType<ForbidResult>(result);
        resourceRegistry.Verify(r => r.GetResource(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        consent.Verify(s => s.CreateRequest(It.IsAny<ConsentRequest>(), It.IsAny<ConsentPartyUrn>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ClaimsPrincipal UserWithConsumerAndScope(string scope) =>
        new(new ClaimsIdentity(new[] { new Claim("consumer", ConsumerClaim), new Claim("scope", scope) }, "test"));

    private static Contracts.ConsentRequestDto ConsentRequestFor(string resource) => new()
    {
        Id = Guid.CreateVersion7(),
        From = Contracts.ConsentPartyUrn.PersonId.Create(PersonIdentifier.Parse("01025161013")),
        To = Contracts.ConsentPartyUrn.OrganizationId.Create(OrganizationNumber.Parse("810419512")),
        ValidTo = DateTimeOffset.UtcNow.AddDays(1),
        ConsentRights =
        [
            new Contracts.ConsentRightDto
            {
                Action = ["read"],
                Resource = [new Contracts.ConsentResourceAttributeDto { Type = "urn:altinn:resource", Value = resource }],
            },
        ],
        RedirectUrl = "https://www.example.org",
    };
}

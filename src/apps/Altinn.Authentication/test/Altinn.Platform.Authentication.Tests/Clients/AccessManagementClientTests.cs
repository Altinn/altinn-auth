using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Altinn.Authentication.Core.Problems;
using Altinn.Authentication.Integration.Configuration;
using Altinn.Authorization.ProblemDetails;
using Altinn.Common.AccessTokenClient.Services;
using Altinn.Platform.Authentication.Core.Models;
using Altinn.Platform.Authentication.Core.Models.AccessPackages;
using Altinn.Platform.Authentication.Core.Models.Rights;
using Altinn.Platform.Authentication.Core.Models.Rights.ConnectionsDtos;
using Altinn.Platform.Authentication.Integration.AccessManagement;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using Xunit;

namespace Altinn.Platform.Authentication.Tests.Clients
{
    /// <summary>
    /// Tests for <see cref="AccessManagementClient"/>, covering that the response body from
    /// Access Management is logged when a delegation check fails (issue #2027).
    /// </summary>
    public class AccessManagementClientTests
    {
        private readonly Mock<ILogger<AccessManagementClient>> _loggerMock = new();

        [Fact]
        public async Task CheckDelegationAccess_Non200_LogsStatusCodePartyResourceAndResponseBody_ReturnsNull()
        {
            // Arrange
            Guid partyUuid = Guid.NewGuid();
            const string resource = "ttd-am-k6";
            const string responseBody = "{\"title\":\"Forbidden\",\"detail\":\"Party does not have permission to perform delegation check\"}";
            var client = CreateClient(CreateHttpClient(HttpStatusCode.Forbidden, responseBody));

            // Act
            ResourceCheckDto? result = await client.CheckDelegationAccess(partyUuid, resource, CancellationToken.None);

            // Assert
            Assert.Null(result);
            VerifyErrorLogged("Forbidden", partyUuid.ToString(), resource, responseBody);
        }

        [Fact]
        public async Task CheckDelegationAccess_Non200_NonJsonBody_DoesNotThrow_LogsRawBody()
        {
            // Arrange: a gateway/proxy error returning plain text instead of ProblemDetails JSON.
            // Before the fix this threw a JsonException and the body was never logged.
            Guid partyUuid = Guid.NewGuid();
            const string responseBody = "502 Bad Gateway - upstream timed out";
            var client = CreateClient(CreateHttpClient(HttpStatusCode.BadGateway, responseBody, "text/plain"));

            // Act
            ResourceCheckDto? result = await client.CheckDelegationAccess(partyUuid, "some-resource", CancellationToken.None);

            // Assert
            Assert.Null(result);
            VerifyErrorLogged("BadGateway", partyUuid.ToString(), responseBody);
        }

        [Fact]
        public async Task CheckDelegationAccess_200_ReturnsDto_NoErrorLogged()
        {
            // Arrange
            const string responseBody = "{\"resource\":{\"refId\":\"ttd-am-k6\"},\"rights\":[{\"right\":{\"key\":\"read\"},\"result\":true}]}";
            var client = CreateClient(CreateHttpClient(HttpStatusCode.OK, responseBody));

            // Act
            ResourceCheckDto? result = await client.CheckDelegationAccess(Guid.NewGuid(), "ttd-am-k6", CancellationToken.None);

            // Assert
            Assert.NotNull(result);
            Assert.Single(result.Rights);
            VerifyNoErrorLogged();
        }

        [Fact]
        public async Task CheckDelegationAccessForAccessPackage_Non200_LogsStatusCodePartyPackagesAndResponseBody_ReturnsProblem()
        {
            // Arrange
            Guid partyId = Guid.NewGuid();
            const string packageUrn = "urn:altinn:accesspackage:skattnaering";
            const string responseBody = "{\"title\":\"Internal Server Error\",\"detail\":\"Delegation check failed unexpectedly\"}";
            var client = CreateClient(CreateHttpClient(HttpStatusCode.InternalServerError, responseBody));

            // Act
            List<Result<AccessPackageDto.Check>> results = [];
            await foreach (Result<AccessPackageDto.Check> result in client.CheckDelegationAccessForAccessPackage(partyId, [packageUrn], CancellationToken.None))
            {
                results.Add(result);
            }

            // Assert
            Result<AccessPackageDto.Check> single = Assert.Single(results);
            Assert.True(single.IsProblem);
            Assert.Equal(Problem.AccessPackage_DelegationCheckFailed.Title, single.Problem!.Title);
            VerifyErrorLogged("InternalServerError", partyId.ToString(), packageUrn, responseBody);
        }

        [Fact]
        public async Task CheckDelegationAccessForAccessPackage_Non200_NonJsonBody_DoesNotThrow_LogsRawBody()
        {
            // Arrange
            Guid partyId = Guid.NewGuid();
            const string responseBody = "Service Unavailable";
            var client = CreateClient(CreateHttpClient(HttpStatusCode.ServiceUnavailable, responseBody, "text/plain"));

            // Act
            List<Result<AccessPackageDto.Check>> results = [];
            await foreach (Result<AccessPackageDto.Check> result in client.CheckDelegationAccessForAccessPackage(partyId, ["urn:altinn:accesspackage:skattnaering"], CancellationToken.None))
            {
                results.Add(result);
            }

            // Assert
            Result<AccessPackageDto.Check> single = Assert.Single(results);
            Assert.True(single.IsProblem);
            VerifyErrorLogged("ServiceUnavailable", responseBody);
        }

        [Fact]
        public async Task RevokeClientFromAgentSystemUser_UsesV2RouteAndClientAgentParams()
        {
            // Arrange
            HttpRequestMessage? captured = null;
            var sut = CreateClient(CreateHttpClient(HttpStatusCode.OK, string.Empty, capture: r => captured = r));
            Guid provider = Guid.NewGuid(), client = Guid.NewGuid(), systemuser = Guid.NewGuid();

            // Act
            await sut.RevokeClientFromAgentSystemUser(provider, client, systemuser, CancellationToken.None);

            // Assert
            Assert.NotNull(captured);
            string url = captured!.RequestUri!.ToString();
            Assert.Contains("/accessmanagement/api/v2/enduser/clientdelegations/agents/clients", url);
            Assert.Contains($"client={client}", url);
            Assert.Contains($"agent={systemuser}", url);
            Assert.DoesNotContain("/api/v1/", url);
            Assert.DoesNotContain("from=", url);
            Assert.DoesNotContain("to=", url);
        }

        [Fact]
        public async Task RevokeDelegatedRightToSystemUser_RevokesByResourceId_SkipsRightWithNoResource()
        {
            // Arrange
            List<HttpRequestMessage> captured = [];
            var sut = CreateClient(CreateHttpClient(HttpStatusCode.OK, string.Empty, capture: captured.Add));
            SystemUserInternalDTO systemUser = new() { Id = Guid.NewGuid().ToString() };

            // A Right with no resource, and a Right where the resource is not the first attribute
            List<Right> rights =
            [
                new(),
                new()
                {
                    Resource =
                    [
                        new AttributePair { Id = "urn:altinn:org", Value = "ttd" },
                        new AttributePair { Id = "urn:altinn:resource", Value = "ske-krav-og-betalinger" }
                    ]
                }
            ];

            // Act
            var result = await sut.RevokeDelegatedRightToSystemUser(Guid.NewGuid(), systemUser, rights);

            // Assert
            Assert.True(result.IsSuccess);
            HttpRequestMessage request = Assert.Single(captured);
            Assert.Equal(HttpMethod.Delete, request.Method);
            Assert.Contains("resource=ske-krav-og-betalinger", request.RequestUri!.ToString());
        }

        [Fact]
        public async Task RevokeDelegatedRightToSystemUser_RightWithNoResourceId_ReturnsProblem()
        {
            // Arrange
            List<HttpRequestMessage> captured = [];
            var sut = CreateClient(CreateHttpClient(HttpStatusCode.OK, string.Empty, capture: captured.Add));
            SystemUserInternalDTO systemUser = new() { Id = Guid.NewGuid().ToString() };

            // A Right with attributes, but none of them a resource, so there is nothing to revoke by id
            List<Right> rights =
            [
                new()
                {
                    Resource =
                    [
                        new AttributePair { Id = "urn:altinn:org", Value = "ttd" },
                        new AttributePair { Id = "urn:altinn:app", Value = "app" }
                    ]
                }
            ];

            // Act
            var result = await sut.RevokeDelegatedRightToSystemUser(Guid.NewGuid(), systemUser, rights);

            // Assert
            Assert.True(result.IsProblem);
            Assert.Equal(Problem.Rights_FailedToRevoke.Title, result.Problem!.Title);
            Assert.Empty(captured);
        }

        [Fact]
        public async Task RevokeSystemUserAsAgent_UsesV2RouteAndAgentParam()
        {
            HttpRequestMessage? captured = null;
            var client = CreateClient(CreateHttpClient(HttpStatusCode.OK, string.Empty, capture: r => captured = r));
            Guid party = Guid.NewGuid(), systemUser = Guid.NewGuid();

            await client.RevokeSystemUserAsAgent(party, systemUser, cascade: true, CancellationToken.None);

            string url = captured!.RequestUri!.ToString();
            Assert.Contains("/accessmanagement/api/v2/enduser/clientdelegations/agents?", url);
            Assert.Contains($"agent={systemUser}", url);
            Assert.DoesNotContain("to=", url);
        }

        [Fact]
        public async Task DeleteSystemUserAssignment_UsesV2RouteAndAgentParam()
        {
            HttpRequestMessage? captured = null;
            var client = CreateClient(CreateHttpClient(HttpStatusCode.OK, string.Empty, capture: r => captured = r));
            Guid facilitator = Guid.NewGuid(), systemUser = Guid.NewGuid();

            await client.DeleteSystemUserAssignment(facilitator, systemUser, CancellationToken.None);

            Assert.Equal(HttpMethod.Delete, captured!.Method);
            string url = captured.RequestUri!.ToString();
            Assert.Contains("/accessmanagement/api/v2/enduser/clientdelegations/agents?", url);
            Assert.Contains($"party={facilitator}", url);
            Assert.Contains($"agent={systemUser}", url);
            Assert.Contains("cascade=true", url);
            Assert.DoesNotContain("to=", url);
        }

        [Fact]
        public async Task GetClientDelegationsForAgent_UsesV2RouteAndAgentParam()
        {
            HttpRequestMessage? captured = null;
            var client = CreateClient(CreateHttpClient(HttpStatusCode.OK, "{\"data\":[]}", capture: r => captured = r));
            Guid provider = Guid.NewGuid(), systemUser = Guid.NewGuid();

            await client.GetClientDelegationsForAgent(systemUser, provider, CancellationToken.None);

            string url = captured!.RequestUri!.ToString();
            Assert.Contains("/accessmanagement/api/v2/enduser/clientdelegations/agents/accesspackages?", url);
            Assert.Contains($"party={provider}", url);
            Assert.Contains($"agent={systemUser}", url);
            Assert.DoesNotContain("to=", url);
        }

        [Fact]
        public async Task DelegateCustomerToAgentSystemUser_UsesV2RouteAndClientAgentParams()
        {
            HttpRequestMessage? captured = null;
            var client = CreateClient(CreateHttpClient(HttpStatusCode.OK, "[]", capture: r => captured = r));
            Guid provider = Guid.NewGuid(), agentClient = Guid.NewGuid(), systemUser = Guid.NewGuid();

            await client.DelegateCustomerToAgentSystemUser(systemUser, new DelegationBatchInputDto(), provider, agentClient, CancellationToken.None);

            string url = captured!.RequestUri!.ToString();
            Assert.Contains("/accessmanagement/api/v2/enduser/clientdelegations/agents/accesspackages?", url);
            Assert.Contains($"party={provider}", url);
            Assert.Contains($"client={agentClient}", url);
            Assert.Contains($"agent={systemUser}", url);
            Assert.DoesNotContain("from=", url);
            Assert.DoesNotContain("to=", url);
        }

        [Fact]
        public async Task GetClientsForFacilitator_MatchAny_UsesV2EnduserRouteWithoutMatchParam()
        {
            HttpRequestMessage? captured = null;
            var client = CreateClient(CreateHttpClient(HttpStatusCode.OK, "{\"data\":[]}", capture: r => captured = r));
            Guid facilitator = Guid.NewGuid();

            await client.GetClientsForFacilitator(facilitator, ["urn:altinn:accesspackage:skattnaering"], matchAllPackages: false, CancellationToken.None);

            string url = captured!.RequestUri!.ToString();
            Assert.Contains("/accessmanagement/api/v2/enduser/clientdelegations/clients?", url);
            Assert.Contains($"party={facilitator}", url);
            Assert.Contains("packages=urn:altinn:accesspackage:skattnaering", url);

            // matchAllPackages: false uses Access Management's OR filtering - no match parameter.
            Assert.DoesNotContain("match=", url);

            // 'clients' takes party/packages only - the from/to -> client/agent rename must NOT apply here.
            Assert.DoesNotContain("from=", url);
            Assert.DoesNotContain("to=", url);
            Assert.DoesNotContain("agent=", url);
        }

        [Fact]
        public async Task GetClientsForFacilitator_MatchAllByDefault_UsesV2EndpointWithMatchAll()
        {
            HttpRequestMessage? captured = null;
            var client = CreateClient(CreateHttpClient(HttpStatusCode.OK, "{\"data\":[]}", capture: r => captured = r));
            Guid facilitator = Guid.NewGuid();

            // matchAllPackages defaults to true.
            await client.GetClientsForFacilitator(facilitator, ["skatt", "lonn"], cancellationToken: CancellationToken.None);

            string url = captured!.RequestUri!.ToString();
            Assert.Contains("/accessmanagement/api/v2/enduser/clientdelegations/clients?", url);
            Assert.Contains("packages=skatt", url);
            Assert.Contains("packages=lonn", url);
            Assert.Contains("match=all", url);
        }

        [Theory]
        [InlineData("http://localhost:5117/accessmanagement/api/v2/")]
        [InlineData("http://localhost:5117/accessmanagement/api/v1")]
        public void Constructor_EndpointNotEndingInV1Slash_Throws(string apiEndpoint)
        {
            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
                () => CreateClient(CreateHttpClient(HttpStatusCode.OK, string.Empty), apiEndpoint: apiEndpoint));
            Assert.Contains("/v1/", ex.Message);
        }

        [Fact]
        public async Task GetClientsForFacilitator_ParsesV2PayloadIncludingNewResourcesField()
        {
            // v2 ClientDto adds a 'resources' array per access entry that the authentication DTO does not
            // model. This verifies the extra field is ignored and the consumed fields still deserialize.
            Guid clientId = Guid.NewGuid();
            string body = $$"""
            {
              "links": { "next": null },
              "data": [
                {
                  "client": { "id": "{{clientId}}", "name": "Acme AS", "type": "Organisasjon" },
                  "access": [
                    {
                      "role": { "urn": "urn:altinn:external-role:ccr:regnskapsforer" },
                      "packages": [ { "urn": "urn:altinn:accesspackage:skattnaering" } ],
                      "resources": [ { "urn": "urn:altinn:resource:some-resource" } ]
                    }
                  ]
                }
              ]
            }
            """;
            var client = CreateClient(CreateHttpClient(HttpStatusCode.OK, body));

            var result = await client.GetClientsForFacilitator(Guid.NewGuid(), [], cancellationToken: CancellationToken.None);

            Assert.False(result.IsProblem);
            var single = Assert.Single(result.Value);
            Assert.Equal(clientId, single.Client.Id);
            var access = Assert.Single(single.Access);
            Assert.Equal("urn:altinn:accesspackage:skattnaering", Assert.Single(access.Packages).Urn);
        }

        [Fact]
        public async Task LookupClientForFacilitator_UsesV2LookupRouteWithClientInBodyAndNoMatch()
        {
            HttpRequestMessage? captured = null;
            string? body = null;
            var client = CreateClient(CreateHttpClient(HttpStatusCode.OK, "{\"data\":[]}", capture: r =>
            {
                captured = r;
                body = r.Content!.ReadAsStringAsync().Result;
            }));
            Guid facilitator = Guid.NewGuid();
            Guid clientId = Guid.NewGuid();

            await client.LookupClientForFacilitator(facilitator, clientId, ["urn:altinn:accesspackage:skattnaering"], CancellationToken.None);

            Assert.Equal(HttpMethod.Post, captured!.Method);
            Assert.EndsWith($"/accessmanagement/api/v2/enduser/clientdelegations/clients/lookup?party={facilitator}", captured.RequestUri!.ToString());
            Assert.Contains($"\"urn:altinn:party:uuid:{clientId}\"", body);
            Assert.Contains("\"urn:altinn:accesspackage:skattnaering\"", body);

            // No match parameter: Access Management's default (any) keeps a client that lacks some of the
            // packages, so the service reports ClientMissingAccessPackages rather than ClientNotFound.
            Assert.DoesNotContain("match", body);
        }

        [Fact]
        public async Task LookupClientForFacilitator_ParsesV2ClientResponse()
        {
            // Shape of Access Management's PaginatedResult<ContractsV2.ClientDto>, including fields we don't model.
            Guid clientId = Guid.NewGuid();
            Guid packageId = Guid.NewGuid();
            string responseBody = $$"""
            {
              "links": { "next": null },
              "data": [
                {
                  "client": { "id": "{{clientId}}", "name": "Acme AS", "type": "Organisasjon", "variant": "AS", "parent": null, "children": [] },
                  "access": [
                    {
                      "role": { "id": "{{Guid.NewGuid()}}", "code": "regnskapsforer", "urn": "urn:altinn:external-role:ccr:regnskapsforer", "children": null },
                      "packages": [ { "id": "{{packageId}}", "urn": "urn:altinn:accesspackage:skattnaering", "areaId": "{{Guid.NewGuid()}}" } ],
                      "resources": [ { "urn": "urn:altinn:resource:some-resource" } ]
                    }
                  ]
                }
              ]
            }
            """;
            var client = CreateClient(CreateHttpClient(HttpStatusCode.OK, responseBody));

            var result = await client.LookupClientForFacilitator(Guid.NewGuid(), clientId, ["urn:altinn:accesspackage:skattnaering"], CancellationToken.None);

            Assert.False(result.IsProblem);
            var single = Assert.Single(result.Value);
            Assert.Equal(clientId, single.Client.Id);
            Assert.Equal("Acme AS", single.Client.Name);
            var access = Assert.Single(single.Access);
            Assert.Equal("urn:altinn:external-role:ccr:regnskapsforer", access.Role.Urn);
            var package = Assert.Single(access.Packages);
            Assert.Equal(packageId, package.Id);
            Assert.Equal("urn:altinn:accesspackage:skattnaering", package.Urn);
        }

        [Theory]
        [InlineData(HttpStatusCode.BadRequest)]
        [InlineData(HttpStatusCode.Unauthorized)]
        [InlineData(HttpStatusCode.Forbidden)]
        public async Task LookupClientForFacilitator_ErrorResponse_ReturnsClientProblem(HttpStatusCode statusCode)
        {
            var client = CreateClient(CreateHttpClient(statusCode, "{\"title\":\"error\"}"));
            ProblemDescriptor expected = statusCode switch
            {
                HttpStatusCode.Unauthorized => Problem.AgentSystemUser_FailedToGetClients_Unauthorized,
                HttpStatusCode.Forbidden => Problem.AgentSystemUser_FailedToGetClients_Forbidden,
                _ => Problem.AgentSystemUser_FailedToGetClients,
            };

            var result = await client.LookupClientForFacilitator(Guid.NewGuid(), Guid.NewGuid(), [], CancellationToken.None);

            Assert.True(result.IsProblem);
            Assert.Equal(expected.ErrorCode, result.Problem!.ErrorCode);
        }

        private static HttpClient CreateHttpClient(HttpStatusCode statusCode, string responseBody, string mediaType = "application/json", Action<HttpRequestMessage>? capture = null)
        {
            Mock<HttpMessageHandler> handlerMock = new();
            handlerMock
                .Protected()
                .Setup<Task<HttpResponseMessage>>(
                    "SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>())
                .Callback<HttpRequestMessage, CancellationToken>((request, _) => capture?.Invoke(request))
                .ReturnsAsync(new HttpResponseMessage(statusCode)
                {
                    Content = new StringContent(responseBody, Encoding.UTF8, mediaType)
                });

            return new HttpClient(handlerMock.Object);
        }

        private AccessManagementClient CreateClient(HttpClient httpClient, string apiEndpoint = "http://localhost:5117/accessmanagement/api/v1/")
        {
            DefaultHttpContext httpContext = new();
            httpContext.Request.Headers.Authorization = "Bearer unittest-token";

            Mock<IHttpContextAccessor> httpContextAccessorMock = new();
            httpContextAccessorMock.Setup(a => a.HttpContext).Returns(httpContext);

            IOptions<AccessManagementSettings> accessManagementSettings = Options.Create(new AccessManagementSettings
            {
                ApiAccessManagementEndpoint = apiEndpoint
            });

            IOptions<PlatformSettings> platformSettings = Options.Create(new PlatformSettings
            {
                JwtCookieName = "AltinnStudioRuntime"
            });

            return new AccessManagementClient(
                httpClient,
                _loggerMock.Object,
                httpContextAccessorMock.Object,
                accessManagementSettings,
                platformSettings,
                new Mock<IWebHostEnvironment>().Object,
                new Mock<IAccessTokenGenerator>().Object);
        }

        private void VerifyErrorLogged(params string[] expectedFragments)
        {
            _loggerMock.Verify(
                l => l.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((state, _) => expectedFragments.All(fragment => state!.ToString()!.Contains(fragment))),
                    It.IsAny<Exception?>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);
        }

        private void VerifyNoErrorLogged()
        {
            _loggerMock.Verify(
                l => l.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception?>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Never);
        }
    }
}

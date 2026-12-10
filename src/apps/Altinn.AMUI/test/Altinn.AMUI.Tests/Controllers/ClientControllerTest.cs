using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Altinn.AMUI.Controllers;
using Altinn.AMUI.Core.Models.ClientDelegation;
using Altinn.AMUI.Core.Models.ClientDelegation.Frontend;
using Altinn.AMUI.Core.Models.Connections;
using Altinn.AMUI.Mocks.Utils;
using Altinn.AMUI.Tests.Utils;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AMUI.Tests.Controllers
{
    /// <summary>
    /// Test class for <see cref="ClientController"></see>
    /// </summary>
    [Collection("ClientController Tests")]
    public class ClientControllerTest : IClassFixture<CustomWebApplicationFactory<ClientController>>
    {
        private readonly string _testDataFolder;
        private readonly HttpClient _client;
        private readonly CustomWebApplicationFactory<ClientController> _factory;

        /// <summary>
        /// Initializes a new instance of the <see cref="ClientControllerTest"/> class.
        /// </summary>
        /// <param name="factory">CustomWebApplicationFactory</param>
        public ClientControllerTest(CustomWebApplicationFactory<ClientController> factory)
        {
            _factory = factory;
            _client = SetupUtils.GetTestClient(factory);
            _testDataFolder = Path.Combine(
                Path.GetDirectoryName(new Uri(typeof(ClientControllerTest).Assembly.Location).LocalPath),
                "Data",
                "ExpectedResults",
                "ClientDelegation");
        }

        private void SetAuthHeader(HttpClient client = null)
        {
            string token = PrincipalUtil.GetToken(1234, 1234, 2);
            (client ?? _client).DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        /// <summary>
        /// Test case: GetMyClients returns the expected list of delegated clients for the authenticated user.
        /// </summary>
        [Fact]
        public async Task GetMyClients_ReturnsClients()
        {
            Guid provider = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            string path = Path.Combine(_testDataFolder, "myClients.json");
            List<MyClientDelegationFE> expectedResponse = Util.GetMockData<List<MyClientDelegationFE>>(path);
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/my/clients?provider={provider}");
            List<MyClientDelegationFE> actualResponse =
                await response.Content.ReadFromJsonAsync<List<MyClientDelegationFE>>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(actualResponse);
            Assert.Equivalent(expectedResponse, actualResponse);
        }

        /// <summary>
        /// Test case: GetMyClients with invalid provider format returns bad request.
        /// </summary>
        [Fact]
        public async Task GetMyClients_InvalidProvider_ReturnsBadRequest()
        {
            SetAuthHeader();
            HttpResponseMessage response = await _client.GetAsync(
                "accessmanagement/api/v1/clientdelegations/my/clients?provider=not-a-guid");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetMyClients returns internal server error when service throws.
        /// </summary>
        [Fact]
        public async Task GetMyClients_ServiceThrowsException_ReturnsInternalServerError()
        {
            Guid provider = Guid.Empty;
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/my/clients?provider={provider}");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetMyClients returns the backend status code and problem details when service throws HttpStatusException.
        /// </summary>
        [Fact]
        public async Task GetMyClients_ServiceThrowsHttpStatusException_ReturnsProblemDetails()
        {
            Guid provider = Guid.Parse("00000000-0000-0000-0000-000000000404");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/my/clients?provider={provider}");
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal((int)HttpStatusCode.NotFound, problemDetails.Status);
            Assert.Equal("Unexpected HttpStatus response", problemDetails.Title);
            Assert.Equal("Downstream message", problemDetails.Detail);
        }

        /// <summary>
        /// Test case: RemoveMyClientProvider returns no content on valid input.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientProvider_ReturnsNoContent()
        {
            Guid provider = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/my/clientproviders?provider={provider}");

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveMyClientProvider with invalid provider format returns bad request.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientProvider_InvalidProvider_ReturnsBadRequest()
        {
            SetAuthHeader();
            HttpResponseMessage response = await _client.DeleteAsync(
                "accessmanagement/api/v1/clientdelegations/my/clientproviders?provider=not-a-guid");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveMyClientProvider returns internal server error when service throws.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientProvider_ServiceThrowsException_ReturnsInternalServerError()
        {
            Guid provider = Guid.Empty;
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/my/clientproviders?provider={provider}");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveMyClientProvider returns the backend status code and problem details when service throws HttpStatusException.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientProvider_ServiceThrowsHttpStatusException_ReturnsProblemDetails()
        {
            Guid provider = Guid.Parse("00000000-0000-0000-0000-000000000404");
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/my/clientproviders?provider={provider}");
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal((int)HttpStatusCode.NotFound, problemDetails.Status);
            Assert.Equal("Unexpected HttpStatus response", problemDetails.Title);
            Assert.Equal("Downstream message", problemDetails.Detail);
        }

        /// <summary>
        /// Test case: RemoveMyClientAccessPackages returns no content on valid input.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientAccessPackages_ReturnsNoContent()
        {
            Guid provider = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            DelegationBatchInputDto payload = new DelegationBatchInputDto
            {
                Values =
                [
                    new DelegationBatchInputDto.Permission
                    {
                        Role = "DAGL",
                        Packages = ["urn:altinn:accesspackage:demo"]
                    }
                ]
            };
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/my/clients?provider={provider}&from={from}")
            {
                Content = JsonContent.Create(payload)
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveMyClientAccessPackages with invalid provider format returns bad request.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientAccessPackages_InvalidProvider_ReturnsBadRequest()
        {
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            DelegationBatchInputDto payload = new DelegationBatchInputDto
            {
                Values =
                [
                    new DelegationBatchInputDto.Permission
                    {
                        Role = "DAGL",
                        Packages = ["urn:altinn:accesspackage:demo"]
                    }
                ]
            };
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/my/clients?provider=not-a-guid&from={from}")
            {
                Content = JsonContent.Create(payload)
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveMyClientAccessPackages returns internal server error when client throws.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientAccessPackages_ClientThrowsException_ReturnsInternalServerError()
        {
            Guid provider = Guid.Empty;
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            DelegationBatchInputDto payload = new DelegationBatchInputDto
            {
                Values =
                [
                    new DelegationBatchInputDto.Permission
                    {
                        Role = "DAGL",
                        Packages = ["urn:altinn:accesspackage:demo"]
                    }
                ]
            };
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/my/clients?provider={provider}&from={from}")
            {
                Content = JsonContent.Create(payload)
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveMyClientAccessPackages returns the backend status code and problem details when client throws HttpStatusException.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientAccessPackages_ClientThrowsHttpStatusException_ReturnsProblemDetails()
        {
            Guid provider = Guid.Parse("00000000-0000-0000-0000-000000000404");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            DelegationBatchInputDto payload = new DelegationBatchInputDto
            {
                Values =
                [
                    new DelegationBatchInputDto.Permission
                    {
                        Role = "DAGL",
                        Packages = ["urn:altinn:accesspackage:demo"]
                    }
                ]
            };
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/my/clients?provider={provider}&from={from}")
            {
                Content = JsonContent.Create(payload)
            };
            HttpResponseMessage response = await _client.SendAsync(request);
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal((int)HttpStatusCode.NotFound, problemDetails.Status);
            Assert.Equal("Unexpected HttpStatus response", problemDetails.Title);
            Assert.Equal("Downstream message", problemDetails.Detail);
        }

        /// <summary>
        /// Test case: RemoveMyClientAccessPackages returns bad request when payload is null.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientAccessPackages_NullPayload_ReturnsBadRequest()
        {
            Guid provider = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/my/clients?provider={provider}&from={from}")
            {
                Content = new StringContent("null", Encoding.UTF8, "application/json")
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetClients returns the expected list of client delegations.
        /// </summary>
        [Fact]
        public async Task GetClients_ReturnsClients()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            string path = Path.Combine(_testDataFolder, "clients.json");
            List<ClientDelegationFE> expectedResponse = Util.GetMockData<List<ClientDelegationFE>>(path);
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/clientdelegations/clients?party={party}");
            List<ClientDelegationFE> actualResponse = await response.Content.ReadFromJsonAsync<List<ClientDelegationFE>>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(actualResponse);
            Assert.Equivalent(expectedResponse, actualResponse);
        }

        /// <summary>
        /// Test case: GetClients with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task GetClients_InvalidParty_ReturnsBadRequest()
        {
            SetAuthHeader();
            HttpResponseMessage response = await _client.GetAsync("accessmanagement/api/v1/clientdelegations/clients?party=not-a-guid");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetClients returns internal server error when service throws.
        /// </summary>
        [Fact]
        public async Task GetClients_ServiceThrowsException_ReturnsInternalServerError()
        {
            Guid party = Guid.Empty;
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/clientdelegations/clients?party={party}");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetClients returns the backend status code and problem details when client throws HttpStatusException.
        /// </summary>
        [Fact]
        public async Task GetClients_ServiceThrowsHttpStatusException_ReturnsProblemDetails()
        {
            Guid party = Guid.Parse("00000000-0000-0000-0000-000000000404");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/clientdelegations/clients?party={party}");
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal((int)HttpStatusCode.NotFound, problemDetails.Status);
            Assert.Equal("Unexpected HttpStatus response", problemDetails.Title);
            Assert.Equal("Downstream message", problemDetails.Detail);
        }

        /// <summary>
        /// Test case: GetAgents returns the expected list of agent delegations.
        /// </summary>
        [Fact]
        public async Task GetAgents_ReturnsAgents()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            string path = Path.Combine(_testDataFolder, "agents.json");
            List<AgentDelegationFE> expectedResponse = Util.GetMockData<List<AgentDelegationFE>>(path);
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/clientdelegations/agents?party={party}");
            List<AgentDelegationFE> actualResponse = await response.Content.ReadFromJsonAsync<List<AgentDelegationFE>>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(actualResponse);
            Assert.Equivalent(expectedResponse, actualResponse);
        }

        /// <summary>
        /// Test case: GetAgents with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task GetAgents_InvalidParty_ReturnsBadRequest()
        {
            SetAuthHeader();
            HttpResponseMessage response = await _client.GetAsync("accessmanagement/api/v1/clientdelegations/agents?party=not-a-guid");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetAgents returns internal server error when service throws.
        /// </summary>
        [Fact]
        public async Task GetAgents_ServiceThrowsException_ReturnsInternalServerError()
        {
            Guid party = Guid.Empty;
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/clientdelegations/agents?party={party}");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetAgents returns the backend status code and problem details when service throws HttpStatusException.
        /// </summary>
        [Fact]
        public async Task GetAgents_ServiceThrowsHttpStatusException_ReturnsProblemDetails()
        {
            Guid party = Guid.Parse("00000000-0000-0000-0000-000000000404");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/clientdelegations/agents?party={party}");
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal((int)HttpStatusCode.NotFound, problemDetails.Status);
            Assert.Equal("Unexpected HttpStatus response", problemDetails.Title);
            Assert.Equal("Downstream message", problemDetails.Detail);
        }

        /// <summary>
        /// Test case: GetAgentAccessPackages returns the expected list of client delegations.
        /// </summary>
        [Fact]
        public async Task GetAgentAccessPackages_ReturnsClients()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            string path = Path.Combine(_testDataFolder, "agentsAccessPackages.json");
            List<ClientDelegationFE> expectedResponse = Util.GetMockData<List<ClientDelegationFE>>(path);
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/clientdelegations/agents/accesspackages?party={party}&to={to}");
            List<ClientDelegationFE> actualResponse = await response.Content.ReadFromJsonAsync<List<ClientDelegationFE>>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(actualResponse);
            Assert.Equivalent(expectedResponse, actualResponse);
        }

        /// <summary>
        /// Test case: GetAgentAccessPackages with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task GetAgentAccessPackages_InvalidParty_ReturnsBadRequest()
        {
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/accesspackages?party=not-a-guid&to={to}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetAgentAccessPackages returns the backend status code and problem details when service throws HttpStatusException.
        /// </summary>
        [Fact]
        public async Task GetAgentAccessPackages_ServiceThrowsHttpStatusException_ReturnsProblemDetails()
        {
            Guid party = Guid.Parse("00000000-0000-0000-0000-000000000404");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/accesspackages?party={party}&to={to}");
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal((int)HttpStatusCode.NotFound, problemDetails.Status);
            Assert.Equal("Unexpected HttpStatus response", problemDetails.Title);
            Assert.Equal("Downstream message", problemDetails.Detail);
        }

        /// <summary>
        /// Test case: GetClientAccessPackages returns the expected list of agent delegations.
        /// </summary>
        [Fact]
        public async Task GetClientAccessPackages_ReturnsAgents()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            string path = Path.Combine(_testDataFolder, "clientsAccessPackages.json");
            List<AgentDelegationFE> expectedResponse = Util.GetMockData<List<AgentDelegationFE>>(path);
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/clientdelegations/clients/accesspackages?party={party}&from={from}");
            List<AgentDelegationFE> actualResponse = await response.Content.ReadFromJsonAsync<List<AgentDelegationFE>>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(actualResponse);
            Assert.Equivalent(expectedResponse, actualResponse);
        }

        /// <summary>
        /// Test case: GetClientAccessPackages with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task GetClientAccessPackages_InvalidParty_ReturnsBadRequest()
        {
            Guid from = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/clients/accesspackages?party=not-a-guid&from={from}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgentAccessPackages returns the expected list of delegations.
        /// </summary>
        [Fact]
        public async Task AddAgentAccessPackages_ReturnsDelegations()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            string path = Path.Combine(_testDataFolder, "agentsAccessPackagesDelegations.json");
            List<DelegationDto> expectedResponse = Util.GetMockData<List<DelegationDto>>(path);
            DelegationBatchInputDto payload = new DelegationBatchInputDto
            {
                Values =
                [
                    new DelegationBatchInputDto.Permission
                    {
                        Role = "DAGL",
                        Packages = ["urn:altinn:accesspackage:demo"]
                    }
                ]
            };
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsJsonAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/accesspackages?party={party}&from={from}&to={to}",
                payload);
            List<DelegationDto> actualResponse = await response.Content.ReadFromJsonAsync<List<DelegationDto>>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(actualResponse);
            Assert.Equivalent(expectedResponse, actualResponse);
        }

        /// <summary>
        /// Test case: AddAgentAccessPackages with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task AddAgentAccessPackages_InvalidParty_ReturnsBadRequest()
        {
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            DelegationBatchInputDto payload = new DelegationBatchInputDto
            {
                Values =
                [
                    new DelegationBatchInputDto.Permission
                    {
                        Role = "DAGL",
                        Packages = ["urn:altinn:accesspackage:demo"]
                    }
                ]
            };
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsJsonAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/accesspackages?party=not-a-guid&from={from}&to={to}",
                payload);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgentAccessPackages returns bad request when payload is null.
        /// </summary>
        [Fact]
        public async Task AddAgentAccessPackages_NullPayload_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpContent content = new StringContent("null", Encoding.UTF8, "application/json");
            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/accesspackages?party={party}&from={from}&to={to}",
                content);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveAgentAccessPackages returns no content on valid input.
        /// </summary>
        [Fact]
        public async Task RemoveAgentAccessPackages_ReturnsNoContent()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            DelegationBatchInputDto payload = new DelegationBatchInputDto
            {
                Values =
                [
                    new DelegationBatchInputDto.Permission
                    {
                        Role = "DAGL",
                        Packages = ["urn:altinn:accesspackage:demo"]
                    }
                ]
            };
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/agents/accesspackages?party={party}&from={from}&to={to}")
            {
                Content = JsonContent.Create(payload)
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveAgentAccessPackages with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task RemoveAgentAccessPackages_InvalidParty_ReturnsBadRequest()
        {
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            DelegationBatchInputDto payload = new DelegationBatchInputDto
            {
                Values =
                [
                    new DelegationBatchInputDto.Permission
                    {
                        Role = "DAGL",
                        Packages = ["urn:altinn:accesspackage:demo"]
                    }
                ]
            };
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/agents/accesspackages?party=not-a-guid&from={from}&to={to}")
            {
                Content = JsonContent.Create(payload)
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveAgentAccessPackages returns internal server error when client throws HttpStatusException.
        /// </summary>
        [Fact]
        public async Task RemoveAgentAccessPackages_ClientThrowsHttpStatusException_ReturnsInternalServerError()
        {
            Guid party = Guid.Parse("00000000-0000-0000-0000-000000000000");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            DelegationBatchInputDto payload = new DelegationBatchInputDto
            {
                Values =
                [
                    new DelegationBatchInputDto.Permission
                    {
                        Role = "DAGL",
                        Packages = ["urn:altinn:accesspackage:demo"]
                    }
                ]
            };

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/agents/accesspackages?party={party}&from={from}&to={to}")
            {
                Content = JsonContent.Create(payload)
            };
            SetAuthHeader();
            HttpResponseMessage response = await _client.SendAsync(request);
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveAgentAccessPackages returns bad request when payload is null.
        /// </summary>
        [Fact]
        public async Task RemoveAgentAccessPackages_NullPayload_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/agents/accesspackages?party={party}&from={from}&to={to}")
            {
                Content = new StringContent("null", Encoding.UTF8, "application/json")
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgent returns an assignment for a valid query.
        /// </summary>
        [Fact]
        public async Task AddAgent_ReturnsAssignment()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            AssignmentDto expectedAssignment = new AssignmentDto
            {
                Id = Guid.Parse("99999999-9999-9999-9999-999999999999"),
                RoleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
                FromId = party,
                ToId = to,
            };
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents?party={party}&to={to}",
                null);

            AssignmentDto assignment = await response.Content.ReadFromJsonAsync<AssignmentDto>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(assignment);
            Assert.Equivalent(expectedAssignment, assignment);
        }

        /// <summary>
        /// Test case: AddAgent with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task AddAgent_InvalidParty_ReturnsBadRequest()
        {
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents?party=not-a-guid&to={to}",
                null);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgent returns an assignment when valid person input is provided.
        /// </summary>
        [Fact]
        public async Task AddPersonAgent_ValidPersonInput_ReturnsAssignment()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            PersonInput personInput = new PersonInput
            {
                PersonIdentifier = "20838198385",
                LastName = "Medaljong"
            };
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/person?party={party}",
                JsonContent.Create(personInput));

            AssignmentDto assignment = await response.Content.ReadFromJsonAsync<AssignmentDto>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(assignment);
            Assert.Equal(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), assignment.ToId);
            Assert.Equal(party, assignment.FromId);
        }

        /// <summary>
        /// Test case: AddAgent returns bad request when SSN (digits only) has invalid length.
        /// </summary>
        [Fact]
        public async Task AddPersonAgent_InvalidSsnLength_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            PersonInput personInput = new PersonInput
            {
                PersonIdentifier = "20838198",
                LastName = "Medaljong",
            };
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/person?party={party}",
                JsonContent.Create(personInput));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgent returns bad request when username is shorter than 6 characters.
        /// </summary>
        [Fact]
        public async Task AddPersonAgent_ShortUsername_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            PersonInput personInput = new PersonInput
            {
                PersonIdentifier = "abcde",
                LastName = "Medaljong",
            };
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/person?party={party}",
                JsonContent.Create(personInput));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgent returns bad request when to is not provided.
        /// </summary>
        [Fact]
        public async Task AddAgent_MissingTo_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents?party={party}",
                null);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddPersonAgent returns bad request when the JSON body is empty.
        /// </summary>
        [Fact]
        public async Task AddPersonAgent_MissingBody_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/person?party={party}",
                new StringContent(string.Empty, Encoding.UTF8, "application/json"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgent returns bad request when person input cannot be deserialized.
        /// </summary>
        [Fact]
        public async Task AddPersonAgent_InvalidJson_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            SetAuthHeader();

            HttpContent content = new StringContent("{invalid json", Encoding.UTF8, "application/json");
            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/person?party={party}",
                content);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgent returns bad request when person input is invalid.
        /// </summary>
        [Fact]
        public async Task AddPersonAgent_InvalidPersonInput_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            SetAuthHeader();

            const string payload = "{\"personIdentifier\":\"123\"}";
            HttpContent content = new StringContent(payload, Encoding.UTF8, "application/json");
            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/person?party={party}",
                content);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgent returns bad request when cleaned person input becomes empty.
        /// </summary>
        [Fact]
        public async Task AddPersonAgent_CleanedPersonInputBecomesEmpty_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            PersonInput personInput = new PersonInput
            {
                PersonIdentifier = "\"\"",
                LastName = "\"\"",
            };
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/person?party={party}",
                JsonContent.Create(personInput));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgent returns internal server error when service throws.
        /// </summary>
        [Fact]
        public async Task AddAgent_ServiceThrowsException_ReturnsInternalServerError()
        {
            Guid party = Guid.Empty;
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents?party={party}&to={to}",
                null);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgent returns the backend status code and problem details when service throws HttpStatusException.
        /// </summary>
        [Fact]
        public async Task AddAgent_ServiceThrowsHttpStatusException_ReturnsProblemDetails()
        {
            Guid party = Guid.Parse("00000000-0000-0000-0000-000000000404");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents?party={party}&to={to}",
                null);
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal((int)HttpStatusCode.NotFound, problemDetails.Status);
            Assert.Equal("Unexpected HttpStatus response", problemDetails.Title);
            Assert.Equal("Downstream message", problemDetails.Detail);
        }

        /// <summary>
        /// Test case: AddAgent returns too many requests when underlying service is rate limited.
        /// </summary>
        [Fact]
        public async Task AddAgent_TooManyRequests_ReturnsTooManyRequests()
        {
            Guid party = Guid.Parse("00000000-0000-0000-0000-000000000429");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents?party={party}&to={to}",
                null);

            Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.Equal((int)HttpStatusCode.TooManyRequests, problemDetails?.Status);
        }

        /// <summary>
        /// Test case: RemoveAgent returns no content for valid inputs.
        /// </summary>
        [Fact]
        public async Task RemoveAgent_ReturnsNoContent()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/agents?party={party}&to={to}");

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveAgent with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task RemoveAgent_InvalidParty_ReturnsBadRequest()
        {
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/agents?party=not-a-guid&to={to}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveAgent returns internal server error when service throws.
        /// </summary>
        [Fact]
        public async Task RemoveAgent_ServiceThrowsException_ReturnsInternalServerError()
        {
            Guid party = Guid.Empty;
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/agents?party={party}&to={to}");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveAgent returns the backend status code and problem details when service throws HttpStatusException.
        /// </summary>
        [Fact]
        public async Task RemoveAgent_ServiceThrowsHttpStatusException_ReturnsProblemDetails()
        {
            Guid party = Guid.Parse("00000000-0000-0000-0000-000000000404");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/agents?party={party}&to={to}");
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal((int)HttpStatusCode.NotFound, problemDetails.Status);
            Assert.Equal("Unexpected HttpStatus response", problemDetails.Title);
            Assert.Equal("Downstream message", problemDetails.Detail);
        }

        /// <summary>
        /// Test case: DeleteSystemUser with valid input returns no content.
        /// </summary>
        [Fact]
        public async Task DeleteSystemUser_ValidInput_ReturnsNoContent()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid systemUser = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/systemuser?party={party}&systemUser={systemUser}");

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// Test case: DeleteSystemUser with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task DeleteSystemUser_InvalidParty_ReturnsBadRequest()
        {
            Guid systemUser = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/systemuser?party=not-a-guid&systemUser={systemUser}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: DeleteSystemUser returns internal server error when the client throws.
        /// </summary>
        [Fact]
        public async Task DeleteSystemUser_ServiceThrowsException_ReturnsInternalServerError()
        {
            Guid party = Guid.Empty;
            Guid systemUser = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/systemuser?party={party}&systemUser={systemUser}");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        /// Test case: DeleteSystemUser returns the backend status code and problem details when the client throws HttpStatusException.
        /// </summary>
        [Fact]
        public async Task DeleteSystemUser_ServiceThrowsHttpStatusException_ReturnsProblemDetails()
        {
            Guid party = Guid.Parse("00000000-0000-0000-0000-000000000404");
            Guid systemUser = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/clientdelegations/systemuser?party={party}&systemUser={systemUser}");
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal("Unexpected HttpStatus response", problemDetails.Title);
            Assert.Equal("Downstream message", problemDetails.Detail);
        }
        /// <summary>
        /// Test case: GetAgentResources returns the resources delegated to an agent, enriched from the resource registry.
        /// </summary>
        [Fact]
        public async Task GetAgentResources_ReturnsEnrichedResources()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/resources?party={party}&to={to}");
            List<ClientDelegationFE> actualResponse = await response.Content.ReadFromJsonAsync<List<ClientDelegationFE>>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            CompactResource resource = Assert.Single(Assert.Single(Assert.Single(actualResponse).Access).Resources);
            Assert.Equal("jks-test-resource", resource.RefId);
            Assert.Equal("JK's Test Ressurs", resource.Details?.Title);
        }

        /// <summary>
        /// Test case: GetAgentResources with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task GetAgentResources_InvalidParty_ReturnsBadRequest()
        {
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/resources?party=not-a-guid&to={to}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetAgentResources surfaces a downstream error status instead of a generic failure.
        /// </summary>
        [Fact]
        public async Task GetAgentResources_DownstreamError_ReturnsProblemDetails()
        {
            Guid party = Guid.Parse("00000000-0000-0000-0000-000000000404");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/resources?party={party}&to={to}");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetAgentResources returns internal server error when the service throws.
        /// </summary>
        [Fact]
        public async Task GetAgentResources_ServiceThrows_ReturnsInternalServerError()
        {
            Guid party = Guid.Parse("00000000-0000-0000-0000-000000000000");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/resources?party={party}&to={to}");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        /// Test case: GetClientResources returns the resources delegated from a client, enriched from the resource registry.
        /// </summary>
        [Fact]
        public async Task GetClientResources_ReturnsEnrichedResources()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/clients/resources?party={party}&from={from}");
            List<AgentDelegationFE> actualResponse = await response.Content.ReadFromJsonAsync<List<AgentDelegationFE>>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            CompactResource resource = Assert.Single(Assert.Single(Assert.Single(actualResponse).Access).Resources);
            Assert.Equal("ske-innrapportering-boligsameie", resource.RefId);
            Assert.Equal("Innrapportering Boligsameie", resource.Details?.Title);
        }

        /// <summary>
        /// Test case: GetClientResources with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task GetClientResources_InvalidParty_ReturnsBadRequest()
        {
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            SetAuthHeader();

            HttpResponseMessage response = await _client.GetAsync(
                $"accessmanagement/api/v1/clientdelegations/clients/resources?party=not-a-guid&from={from}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgentResources returns a delegation per delegated resource.
        /// </summary>
        [Fact]
        public async Task AddAgentResources_ReturnsDelegations()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsJsonAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/resources?party={party}&from={from}&to={to}",
                ResourcePayload());
            List<ResourceDelegationDto> actualResponse = await response.Content.ReadFromJsonAsync<List<ResourceDelegationDto>>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            ResourceDelegationDto delegation = Assert.Single(actualResponse);
            Assert.Equal(from, delegation.FromId);
            Assert.Equal(to, delegation.ToId);
        }

        /// <summary>
        /// Test case: AddAgentResources with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task AddAgentResources_InvalidParty_ReturnsBadRequest()
        {
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpResponseMessage response = await _client.PostAsJsonAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/resources?party=not-a-guid&from={from}&to={to}",
                ResourcePayload());

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: AddAgentResources returns bad request when payload is null.
        /// </summary>
        [Fact]
        public async Task AddAgentResources_NullPayload_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpContent content = new StringContent("null", Encoding.UTF8, "application/json");
            HttpResponseMessage response = await _client.PostAsync(
                $"accessmanagement/api/v1/clientdelegations/agents/resources?party={party}&from={from}&to={to}",
                content);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveAgentResources returns no content on valid input.
        /// </summary>
        [Fact]
        public async Task RemoveAgentResources_ReturnsNoContent()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/agents/resources?party={party}&from={from}&to={to}")
            {
                Content = JsonContent.Create(ResourcePayload())
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveAgentResources returns bad request when payload is null.
        /// </summary>
        [Fact]
        public async Task RemoveAgentResources_NullPayload_ReturnsBadRequest()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            Guid to = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/agents/resources?party={party}&from={from}&to={to}")
            {
                Content = new StringContent("null", Encoding.UTF8, "application/json")
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveMyClientResources returns no content on valid input.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientResources_ReturnsNoContent()
        {
            Guid provider = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/my/clients/resources?provider={provider}&from={from}")
            {
                Content = JsonContent.Create(ResourcePayload())
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// Test case: RemoveMyClientResources returns bad request when payload is null.
        /// </summary>
        [Fact]
        public async Task RemoveMyClientResources_NullPayload_ReturnsBadRequest()
        {
            Guid provider = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid from = Guid.Parse("7a7a7a7a-7a7a-7a7a-7a7a-7a7a7a7a7a7a");
            SetAuthHeader();

            HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"accessmanagement/api/v1/clientdelegations/my/clients/resources?provider={provider}&from={from}")
            {
                Content = new StringContent("null", Encoding.UTF8, "application/json")
            };
            HttpResponseMessage response = await _client.SendAsync(request);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        private static ResourceDelegationBatchInputDto ResourcePayload()
        {
            return new ResourceDelegationBatchInputDto
            {
                Values =
                [
                    new ResourceDelegationBatchInputDto.Permission
                    {
                        Role = "rettighetshaver",
                        Resources = ["jks-test-resource"]
                    }
                ]
            };
        }
    }
}

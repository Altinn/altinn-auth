using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Altinn.AMUI.Controllers;
using Altinn.AMUI.Core.Models.Request.Frontend;
using Altinn.AMUI.Mocks.Utils;
using Altinn.AMUI.Tests.Utils;

namespace Altinn.AMUI.Tests.Controllers
{
    /// <summary>
    ///     Test class for <see cref="RequestControllerTest"></see>
    /// </summary>
    [Collection("RequestControllerTest")]
    public class RequestControllerTest : IClassFixture<CustomWebApplicationFactory<RequestController>>
    {
        private readonly HttpClient _client;
        private readonly string _expectedDataPath = "Data/ExpectedResults";

        /// <summary>
        ///     Constructor setting up factory, test client and dependencies
        /// </summary>
        /// <param name="factory">CustomWebApplicationFactory</param>
        public RequestControllerTest(CustomWebApplicationFactory<RequestController> factory)
        {
            _client = SetupUtils.GetTestClient(factory);
            string token = PrincipalUtil.GetAccessToken("sbl.authorization");
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        /// <summary>
        ///     Test case: GetSentRequests returns sent requests for party
        ///     Expected: GetSentRequests returns the requests sent by a party
        /// </summary>
        [Fact]
        public async Task GetSentRequests_ReturnsRequestsForParty()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string path = Path.Combine(_expectedDataPath, "Request", "getSentRequests.json");
            IEnumerable<RequestFE> expectedResponse = Util.GetMockData<IEnumerable<RequestFE>>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent?party={party}&to={toParty}");
            IEnumerable<RequestFE> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<RequestFE>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertCollections(expectedResponse.ToList(), actualResponse.ToList(), AssertionUtil.AssertEqual);
        }

        /// <summary>
        ///     Test case: GetEnrichedSentResourceRequests returns sent requests for party with resource data included
        ///     Expected: GetEnrichedSentResourceRequests returns the requests sent by a party with resource data included
        /// </summary>
        [Fact]
        public async Task GetEnrichedSentResourceRequests_ReturnsRequestsForParty()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string path = Path.Combine(_expectedDataPath, "Request", "getEnrichedSentResourceRequests.json");
            IEnumerable<EnrichedResourceRequest> expectedResponse = Util.GetMockData<IEnumerable<EnrichedResourceRequest>>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent/resource?party={party}&to={toParty}");
            IEnumerable<EnrichedResourceRequest> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<EnrichedResourceRequest>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertCollections(expectedResponse.ToList(), actualResponse.ToList(), AssertionUtil.AssertEqual);
        }

        /// <summary>
        ///     Test case: GetEnrichedSentResourceRequests encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetEnrichedSentResourceRequests_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent/resource?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetEnrichedSentResourceRequests encounters an HttpStatusException
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetEnrichedSentResourceRequests_HttpStatusException()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent/resource?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetEnrichedSentResourceRequests encounters an NotFoundException due to invalid resource reference in request
        ///     Expected: Returns 404 Not Found
        /// </summary>
        [Fact]
        public async Task GetEnrichedSentResourceRequests_NotFoundException()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "22222222-2222-2222-2222-222222222222";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent/resource?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetReceivedRequests returns received requests for party
        ///     Expected: GetReceivedRequests returns the requests received by a party
        /// </summary>
        [Fact]
        public async Task GetReceivedRequests_ReturnsRequestsForParty()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string fromParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string path = Path.Combine(_expectedDataPath, "Request", "getReceivedRequests.json");
            IEnumerable<RequestFE> expectedResponse = Util.GetMockData<IEnumerable<RequestFE>>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received?party={party}&from={fromParty}");
            IEnumerable<RequestFE> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<RequestFE>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertCollections(expectedResponse.ToList(), actualResponse.ToList(), AssertionUtil.AssertEqual);
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequests returns received requests for party with resource data included
        ///     Expected: GetEnrichedReceivedResourceRequests returns the requests received by a party with resource data included
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequests_ReturnsRequestsForParty()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string fromParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string path = Path.Combine(_expectedDataPath, "Request", "getEnrichedReceivedResourceRequests.json");
            IEnumerable<EnrichedResourceRequest> expectedResponse = Util.GetMockData<IEnumerable<EnrichedResourceRequest>>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/resource?party={party}&from={fromParty}");
            IEnumerable<EnrichedResourceRequest> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<EnrichedResourceRequest>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertCollections(expectedResponse.ToList(), actualResponse.ToList(), AssertionUtil.AssertEqual);
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequests encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequests_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/resource?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequests encounters an HttpStatusException
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequests_HttpStatusException()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/resource?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequests encounters a NotFoundException due to invalid resource reference in request
        ///     Expected: Returns 404 Not Found
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequests_NotFoundException()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "22222222-2222-2222-2222-222222222222";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/resource?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: EnrichedPackageRequest endpoints return package requests for a party with package data included
        ///     Expected: The sent and received endpoints return the expected enriched package request collections
        /// </summary>
        [Theory]
        [InlineData("sent", "to", "getEnrichedSentPackageRequests.json")]
        [InlineData("received", "from", "getEnrichedReceivedPackageRequests.json")]
        public async Task GetEnrichedPackageRequests_ReturnsRequestsForParty(string routeSegment, string relatedPartyQueryName, string expectedFileName)
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string relatedParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string path = Path.Combine(_expectedDataPath, "Request", expectedFileName);
            IEnumerable<EnrichedPackageRequest> expectedResponse = Util.GetMockData<IEnumerable<EnrichedPackageRequest>>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync(
                $"accessmanagement/api/v1/request/{routeSegment}/package?party={party}&{relatedPartyQueryName}={relatedParty}");

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            IEnumerable<EnrichedPackageRequest> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<EnrichedPackageRequest>>();
            AssertionUtil.AssertCollections(expectedResponse.ToList(), actualResponse.ToList(), AssertionUtil.AssertEqual);
        }

        /// <summary>
        ///     Test case: EnrichedPackageRequest endpoints surface the correct status codes for error scenarios
        ///     Expected: The sent and received endpoints return the expected status for each trigger party
        /// </summary>
        [Theory]
        [InlineData("sent", "00000000-0000-0000-0000-000000000000", HttpStatusCode.InternalServerError)]
        [InlineData("received", "00000000-0000-0000-0000-000000000000", HttpStatusCode.InternalServerError)]
        [InlineData("sent", "11111111-1111-1111-1111-111111111111", HttpStatusCode.BadRequest)]
        [InlineData("received", "11111111-1111-1111-1111-111111111111", HttpStatusCode.BadRequest)]
        [InlineData("sent", "22222222-2222-2222-2222-222222222222", HttpStatusCode.NotFound)]
        [InlineData("received", "22222222-2222-2222-2222-222222222222", HttpStatusCode.NotFound)]
        public async Task GetEnrichedPackageRequests_ReturnsExpectedStatusCodeForErrors(
            string routeSegment,
            string party,
            HttpStatusCode expectedStatusCode)
        {
            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/{routeSegment}/package?party={party}");

            // Assert
            Assert.Equal(expectedStatusCode, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetRequest returns a single request by id
        ///     Expected: GetRequest returns the correct request
        /// </summary>
        [Fact]
        public async Task GetRequest_ReturnsSingleRequest()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";
            string path = Path.Combine(_expectedDataPath, "Request", "getRequest.json");
            RequestFE expectedResponse = Util.GetMockData<RequestFE>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/{requestId}?party={party}");
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
        }

        /// <summary>
        ///     Test case: GetDraftRequest returns a single draft request by id
        ///     Expected: GetDraftRequest returns the correct draft request
        /// </summary>
        [Fact]
        public async Task GetDraftRequest_ReturnsSingleDraftRequest()
        {
            // Arrange
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";
            string path = Path.Combine(_expectedDataPath, "Request", "getEnrichedDraftRequest.json");
            EnrichedResourceRequest expectedResponse = Util.GetMockData<EnrichedResourceRequest>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/draft/{requestId}");
            EnrichedResourceRequest actualResponse = await httpResponse.Content.ReadFromJsonAsync<EnrichedResourceRequest>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
        }

        /// <summary>
        ///     Test case: GetDraftRequest returns a single draft request for an access package by id
        ///     Expected: GetDraftRequest returns the draft request enriched with the access package
        /// </summary>
        [Fact]
        public async Task GetDraftRequest_ReturnsSingleDraftPackageRequest()
        {
            // Arrange
            string requestId = "44444444-4444-4444-4444-444444444444";
            string path = Path.Combine(_expectedDataPath, "Request", "getEnrichedDraftPackageRequest.json");
            EnrichedPackageRequest expectedResponse = Util.GetMockData<EnrichedPackageRequest>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/draft/{requestId}");
            EnrichedPackageRequest actualResponse = await httpResponse.Content.ReadFromJsonAsync<EnrichedPackageRequest>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
        }

        /// <summary>
        ///     Test case: GetDraftRequest encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetDraftRequest_InternalServerError()
        {
            // Arrange
            string requestId = "00000000-0000-0000-0000-000000000000"; // This ID triggers an internal error in the mock

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/draft/{requestId}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetDraftRequest encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task GetDraftRequest_HttpStatusException()
        {
            // Arrange
            string requestId = "11111111-1111-1111-1111-111111111111"; // This ID triggers an HttpStatusException in the mock

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/draft/{requestId}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetDraftRequest encounters a NotFoundException from the backend
        ///     Expected: Returns the status code from the exception (NotFound)
        /// </summary>
        [Fact]
        public async Task GetDraftRequest_NotFoundException()
        {
            // Arrange
            string requestId = "22222222-2222-2222-2222-222222222222"; // This ID triggers a NotFoundException in the mock

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/draft/{requestId}");

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: CreateResourceRequest creates a resource request
        ///     Expected: CreateResourceRequest returns request
        /// </summary>
        [Fact]
        public async Task CreateResourceRequest_ReturnsRequest()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string resourceId = "1337";
            string path = Path.Combine(_expectedDataPath, "Request", "getRequest.json");
            RequestFE expectedResponse = Util.GetMockData<RequestFE>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/request/resource?party={party}&to={toParty}&resource={resourceId}", null);
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
        }

        /// <summary>
        ///     Test case: CreatePackageRequest creates a package request
        ///     Expected: CreatePackageRequest returns a request where resourceId is null when a package is requested
        /// </summary>
        [Fact]
        public async Task CreatePackageRequest_ReturnsRequestWithNullResourceId()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string packageId = "urn:altinn:accesspackage:agriculture";
            string path = Path.Combine(_expectedDataPath, "Request", "getPackageRequest.json");
            RequestFE expectedResponse = Util.GetMockData<RequestFE>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/request/package?party={party}&to={toParty}&package={packageId}", null);
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
            Assert.Null(actualResponse.ResourceId);
        }

        /// <summary>
        ///     Test case: CreateResourceRequest creates a resource request
        ///     Expected: CreateResourceRequest returns a request where packageId is null when a resource is requested
        /// </summary>
        [Fact]
        public async Task CreateResourceRequest_ReturnsRequestWithNullPackageId()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string resourceId = "1337";
            string path = Path.Combine(_expectedDataPath, "Request", "getRequest.json");
            RequestFE expectedResponse = Util.GetMockData<RequestFE>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/request/resource?party={party}&to={toParty}&resource={resourceId}", null);
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
            Assert.Null(actualResponse.PackageId);
        }

        /// <summary>
        ///     Test case: WithdrawRequest withdraws a request
        ///     Expected: WithdrawRequest returns request
        /// </summary>
        [Fact]
        public async Task WithdrawRequest_ReturnsRequest()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";
            string path = Path.Combine(_expectedDataPath, "Request", "getRequest.json");
            RequestFE expectedResponse = Util.GetMockData<RequestFE>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.DeleteAsync($"accessmanagement/api/v1/request/sent/withdraw?party={party}&id={requestId}");
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
        }

        /// <summary>
        ///     Test case: GetSentResourceRequestsV2 returns sent resource requests with the requested rights
        ///     Expected: The requested right keys are returned, and left out for a request for the whole resource. A status that is not known here is passed on
        /// </summary>
        [Fact]
        public async Task GetSentResourceRequestsV2_ReturnsRequestsWithRightKeys()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string path = Path.Combine(_expectedDataPath, "Request", "getSentRequestsWithRightKeys.json");
            IEnumerable<RequestFE> expectedResponse = Util.GetMockData<IEnumerable<RequestFE>>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/sent?party={party}&to={toParty}&status=Pending");
            IEnumerable<RequestFE> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<RequestFE>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertCollections(expectedResponse.ToList(), actualResponse.ToList(), AssertionUtil.AssertEqual);
        }

        /// <summary>
        ///     Test case: GetSentResourceRequestsV2 gets an error response from the backend
        ///     Expected: Returns the status code from the backend
        /// </summary>
        [Fact]
        public async Task GetSentResourceRequestsV2_HttpStatusException()
        {
            // Arrange
            string party = "11111111-1111-1111-1111-111111111111";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/sent?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequestsV2 returns received resource requests with the requested and approved rights
        ///     Expected: The right keys and the resource are returned for each request, and right keys are left out for a request for the whole resource
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequestsV2_ReturnsRequestsWithRightKeys()
        {
            // Arrange
            string party = "feb51634-0042-4ab0-a9db-8705300141a6";
            string fromParty = "167536b5-f8ed-4c5a-8f48-0279507e53ae";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/received/resource?party={party}&from={fromParty}");
            List<EnrichedResourceRequest> actualResponse = await httpResponse.Content.ReadFromJsonAsync<List<EnrichedResourceRequest>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal(4, actualResponse.Count);

            EnrichedResourceRequest selectedRights = actualResponse.Single(r => r.Id == Guid.Parse("c0ffee00-0000-0000-0000-000000000001"));
            Assert.Equal(["read"], selectedRights.RequestedRightKeys);
            Assert.Null(selectedRights.ApprovedRightKeys);
            Assert.Equal("ske-innrapportering-boligsameie", selectedRights.ResourceId);
            Assert.Equal("ske-innrapportering-boligsameie", selectedRights.Resource.Identifier);

            EnrichedResourceRequest wholeResource = actualResponse.Single(r => r.Id == Guid.Parse("c0ffee00-0000-0000-0000-000000000002"));
            Assert.Null(wholeResource.RequestedRightKeys);
            Assert.Null(wholeResource.ApprovedRightKeys);
            Assert.Equal("appid-136", wholeResource.Resource.Identifier);
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequestsV2 returns a request that was approved with other rights than requested
        ///     Expected: The status ApprovedWithAdjustments, the rights given and the name of the one who approved are returned
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequestsV2_ReturnsApprovedRightKeysForAdjustedRequest()
        {
            // Arrange
            string party = "feb51634-0042-4ab0-a9db-8705300141a6";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/received/resource?party={party}&status=Approved&status=ApprovedWithAdjustments");
            string json = await httpResponse.Content.ReadAsStringAsync();
            List<EnrichedResourceRequest> actualResponse = JsonSerializer.Deserialize<List<EnrichedResourceRequest>>(json, JsonSerializerOptions.Web);

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);

            EnrichedResourceRequest adjusted = actualResponse.Single(r => r.Id == Guid.Parse("c0ffee00-0000-0000-0000-000000000003"));
            Assert.Equal(["read"], adjusted.RequestedRightKeys);
            Assert.Equal(["read", "write"], adjusted.ApprovedRightKeys);
            Assert.Equal("Sein Dyktig Mår", adjusted.LastUpdatedByName);
            Assert.Equal("ApprovedWithAdjustments", GetStatus(json, adjusted.Id));
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequestsV2 gets a request with a status that is not known here
        ///     Expected: The request is returned, and the status is passed on as it is
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequestsV2_PassesOnUnknownStatus()
        {
            // Arrange
            string party = "feb51634-0042-4ab0-a9db-8705300141a6";
            Guid requestId = Guid.Parse("c0ffee00-0000-0000-0000-000000000004");

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/received/resource?party={party}");
            string json = await httpResponse.Content.ReadAsStringAsync();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal("StatusAddedLater", GetStatus(json, requestId));
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequestsV2 gets an error response from the backend
        ///     Expected: Returns the status code from the backend
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequestsV2_HttpStatusException()
        {
            // Arrange
            string party = "11111111-1111-1111-1111-111111111111";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/received/resource?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequestsV2 returns received resource requests with the requested and approved rights
        ///     Expected: The right keys and the resource are returned for each request, and right keys are left out for a request for the whole resource
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequestsV2_ReturnsRequestsWithRightKeys()
        {
            // Arrange
            string party = "feb51634-0042-4ab0-a9db-8705300141a6";
            string fromParty = "167536b5-f8ed-4c5a-8f48-0279507e53ae";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/received/resource?party={party}&from={fromParty}");
            List<EnrichedResourceRequest> actualResponse = await httpResponse.Content.ReadFromJsonAsync<List<EnrichedResourceRequest>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal(4, actualResponse.Count);

            EnrichedResourceRequest selectedRights = actualResponse.Single(r => r.Id == Guid.Parse("c0ffee00-0000-0000-0000-000000000001"));
            Assert.Equal(["read"], selectedRights.RequestedRightKeys);
            Assert.Null(selectedRights.ApprovedRightKeys);
            Assert.Equal("ske-innrapportering-boligsameie", selectedRights.ResourceId);
            Assert.Equal("ske-innrapportering-boligsameie", selectedRights.Resource.Identifier);

            EnrichedResourceRequest wholeResource = actualResponse.Single(r => r.Id == Guid.Parse("c0ffee00-0000-0000-0000-000000000002"));
            Assert.Null(wholeResource.RequestedRightKeys);
            Assert.Null(wholeResource.ApprovedRightKeys);
            Assert.Equal("appid-136", wholeResource.Resource.Identifier);
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequestsV2 returns a request that was approved with other rights than requested
        ///     Expected: The status ApprovedWithAdjustments, the rights given and the name of the one who approved are returned
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequestsV2_ReturnsApprovedRightKeysForAdjustedRequest()
        {
            // Arrange
            string party = "feb51634-0042-4ab0-a9db-8705300141a6";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/received/resource?party={party}&status=Approved&status=ApprovedWithAdjustments");
            string json = await httpResponse.Content.ReadAsStringAsync();
            List<EnrichedResourceRequest> actualResponse = JsonSerializer.Deserialize<List<EnrichedResourceRequest>>(json, JsonSerializerOptions.Web);

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);

            EnrichedResourceRequest adjusted = actualResponse.Single(r => r.Id == Guid.Parse("c0ffee00-0000-0000-0000-000000000003"));
            Assert.Equal(["read"], adjusted.RequestedRightKeys);
            Assert.Equal(["read", "write"], adjusted.ApprovedRightKeys);
            Assert.Equal("Sein Dyktig Mår", adjusted.LastUpdatedByName);
            Assert.Equal("ApprovedWithAdjustments", GetStatus(json, adjusted.Id));
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequestsV2 gets a request with a status that is not known here
        ///     Expected: The request is returned, and the status is passed on as it is
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequestsV2_PassesOnUnknownStatus()
        {
            // Arrange
            string party = "feb51634-0042-4ab0-a9db-8705300141a6";
            Guid requestId = Guid.Parse("c0ffee00-0000-0000-0000-000000000004");

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/received/resource?party={party}");
            string json = await httpResponse.Content.ReadAsStringAsync();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal("StatusAddedLater", GetStatus(json, requestId));
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequestsV2 gets an error response from the backend
        ///     Expected: Returns the status code from the backend
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequestsV2_HttpStatusException()
        {
            // Arrange
            string party = "11111111-1111-1111-1111-111111111111";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/received/resource?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequestsV2 encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequestsV2_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/v2/received/resource?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: CreateResourceRequestV2 creates a request for the chosen rights
        ///     Expected: Returns the request with the requested right keys
        /// </summary>
        [Fact]
        public async Task CreateResourceRequestV2_ReturnsRequestWithRightKeys()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string resourceId = "ske-innrapportering-boligsameie";
            List<string> rightKeys = ["read", "write"];

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsJsonAsync($"accessmanagement/api/v1/request/v2/resource?party={party}&to={toParty}&resource={resourceId}", rightKeys);
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal(resourceId, actualResponse.ResourceId);
            Assert.Equal(rightKeys, actualResponse.RequestedRightKeys);
        }

        /// <summary>
        ///     Test case: CreateResourceRequestV2 without a body requests the whole resource
        ///     Expected: Returns the request without requested right keys
        /// </summary>
        [Fact]
        public async Task CreateResourceRequestV2_WithoutRightKeys_ReturnsRequest()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string path = Path.Combine(_expectedDataPath, "Request", "getRequest.json");
            RequestFE expectedResponse = Util.GetMockData<RequestFE>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/request/v2/resource?party={party}&to={toParty}&resource=ske-innrapportering-boligsameie", null);
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
        }

        /// <summary>
        ///     Test case: CreateResourceRequestV2 gets a validation error from the backend
        ///     Expected: Returns the status code from the backend
        /// </summary>
        [Fact]
        public async Task CreateResourceRequestV2_HttpStatusException()
        {
            // Arrange
            string party = "11111111-1111-1111-1111-111111111111";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsJsonAsync($"accessmanagement/api/v1/request/v2/resource?party={party}&to={toParty}&resource=ske-innrapportering-boligsameie", new List<string> { "unknown" });

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: UpdateResourceRequest changes the rights asked for in a pending request
        ///     Expected: Returns the request with the new right keys
        /// </summary>
        [Fact]
        public async Task UpdateResourceRequest_ReturnsRequestWithRightKeys()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";
            List<string> rightKeys = ["write"];

            // Act
            HttpResponseMessage httpResponse = await _client.PutAsJsonAsync($"accessmanagement/api/v1/request/v2/sent/resource?party={party}&id={requestId}", rightKeys);
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal(Guid.Parse(requestId), actualResponse.Id);
            Assert.Equal(rightKeys, actualResponse.RequestedRightKeys);
        }

        /// <summary>
        ///     Test case: UpdateResourceRequest gets a validation error from the backend
        ///     Expected: Returns the status code from the backend
        /// </summary>
        [Fact]
        public async Task UpdateResourceRequest_HttpStatusException()
        {
            // Arrange
            string party = "11111111-1111-1111-1111-111111111111";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.PutAsJsonAsync($"accessmanagement/api/v1/request/v2/sent/resource?party={party}&id={requestId}", new List<string> { "unknown" });

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: CreateResourceRequestV2 is given a right key the backend rejects
        ///     Expected: Returns 400 with the validation error code from the backend
        /// </summary>
        [Fact]
        public async Task CreateResourceRequestV2_InvalidRightKey_ReturnsValidationError()
        {
            // Act
            HttpResponseMessage httpResponse = await _client.PostAsJsonAsync("accessmanagement/api/v1/request/v2/resource?party=167536b5-f8ed-4c5a-8f48-0279507e53ae&to=feb51634-0042-4ab0-a9db-8705300141a6&resource=ske-innrapportering-boligsameie", new List<string> { "unknown" });

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
            Assert.Contains("AM.VLD-00054", await httpResponse.Content.ReadAsStringAsync());
        }

        /// <summary>
        ///     Test case: UpdateResourceRequest is given a right key the backend rejects
        ///     Expected: Returns 400 with the validation error code from the backend
        /// </summary>
        [Fact]
        public async Task UpdateResourceRequest_InvalidRightKey_ReturnsValidationError()
        {
            // Act
            HttpResponseMessage httpResponse = await _client.PutAsJsonAsync("accessmanagement/api/v1/request/v2/sent/resource?party=167536b5-f8ed-4c5a-8f48-0279507e53ae&id=da45b77b-a068-4d53-b6be-0837cc9c5a3f", new List<string> { "unknown" });

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
            Assert.Contains("AM.VLD-00054", await httpResponse.Content.ReadAsStringAsync());
        }

        /// <summary>
        ///     Test case: GetSentRequestsCount returns count for party
        ///     Expected: GetSentRequestsCount returns an integer count
        /// </summary>
        [Fact]
        public async Task GetSentRequestsCount_ReturnsCountForParty()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent/count?party={party}&status=Pending");
            int actualResponse = await httpResponse.Content.ReadFromJsonAsync<int>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal(3, actualResponse);
        }

        /// <summary>
        ///     Test case: GetSentRequestsCount encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetSentRequestsCount_InternalServerError()
        {
            // Arrange
            string party = "00000000-0000-0000-0000-000000000000";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent/count?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetSentRequestsCount encounters an HttpStatusException
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task GetSentRequestsCount_HttpStatusException()
        {
            // Arrange
            string party = "11111111-1111-1111-1111-111111111111";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent/count?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetReceivedRequestsCount returns count for party
        ///     Expected: GetReceivedRequestsCount returns an integer count
        /// </summary>
        [Fact]
        public async Task GetReceivedRequestsCount_ReturnsCountForParty()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/count?party={party}&status=Pending");
            int actualResponse = await httpResponse.Content.ReadFromJsonAsync<int>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal(3, actualResponse);
        }

        /// <summary>
        ///     Test case: GetReceivedRequestsCount encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetReceivedRequestsCount_InternalServerError()
        {
            // Arrange
            string party = "00000000-0000-0000-0000-000000000000";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/count?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetReceivedRequestsCount encounters an HttpStatusException
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task GetReceivedRequestsCount_HttpStatusException()
        {
            // Arrange
            string party = "11111111-1111-1111-1111-111111111111";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/count?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetReceivedRequestsCountForSubunits returns count for each subunit of the party
        ///     Expected: GetReceivedRequestsCountForSubunits returns the subunits with their counts
        /// </summary>
        [Fact]
        public async Task GetReceivedRequestsCountForSubunits_ReturnsCountForSubunits()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/count/subunits?party={party}&status=Pending");
            List<ReceivedRequestCountSubunitFE> actualResponse = await httpResponse.Content.ReadFromJsonAsync<List<ReceivedRequestCountSubunitFE>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal(2, actualResponse.Count);
            Assert.Equal(Guid.Parse("0195efb8-7c80-7cb0-a2b6-8f5c1e4b2a11"), actualResponse[0].Party.Id);
            Assert.Equal("BAKER AS AVD OSLO", actualResponse[0].Party.Name);
            Assert.Equal("910000001", actualResponse[0].Party.OrganizationIdentifier);
            Assert.Equal("BEDR", actualResponse[0].Party.UnitType);
            Assert.Equal(3, actualResponse[0].Count);
            Assert.Equal(0, actualResponse[1].Count);
        }

        /// <summary>
        ///     Test case: GetReceivedRequestsCountForSubunits encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetReceivedRequestsCountForSubunits_InternalServerError()
        {
            // Arrange
            string party = "00000000-0000-0000-0000-000000000000";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/count/subunits?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetReceivedRequestsCountForSubunits encounters an HttpStatusException
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task GetReceivedRequestsCountForSubunits_HttpStatusException()
        {
            // Arrange
            string party = "11111111-1111-1111-1111-111111111111";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/count/subunits?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetSentRequests encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetSentRequests_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetSentRequests encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task GetSentRequests_HttpStatusException()
        {
            // Arrange - Triggers ThrowHttpStatusExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetReceivedRequests encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetReceivedRequests_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetReceivedRequests encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task GetReceivedRequests_HttpStatusException()
        {
            // Arrange - Triggers ThrowHttpStatusExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetRequest encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task GetRequest_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/{requestId}?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetRequest encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task GetRequest_HttpStatusException()
        {
            // Arrange - Triggers ThrowHttpStatusExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/{requestId}?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: CreateResourceRequest encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task CreateResourceRequest_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string resourceId = "1337";

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/request/resource?party={party}&to={toParty}&resource={resourceId}", null);

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: CreateResourceRequest encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task CreateResourceRequest_HttpStatusException()
        {
            // Arrange - Triggers ThrowHttpStatusExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string resourceId = "1337";

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/request/resource?party={party}&to={toParty}&resource={resourceId}", null);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: CreatePackageRequest encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task CreatePackageRequest_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string packageId = "urn:altinn:accesspackage:agriculture";

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/request/package?party={party}&to={toParty}&package={packageId}", null);

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: CreatePackageRequest encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task CreatePackageRequest_HttpStatusException()
        {
            // Arrange - Triggers ThrowHttpStatusExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string packageId = "urn:altinn:accesspackage:agriculture";

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/request/package?party={party}&to={toParty}&package={packageId}", null);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: WithdrawRequest encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task WithdrawRequest_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.DeleteAsync($"accessmanagement/api/v1/request/sent/withdraw?party={party}&id={requestId}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: WithdrawRequest encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task WithdrawRequest_HttpStatusException()
        {
            // Arrange - Triggers ThrowHttpStatusExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.DeleteAsync($"accessmanagement/api/v1/request/sent/withdraw?party={party}&id={requestId}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: ConfirmRequest confirms a draft request
        ///     Expected: ConfirmRequest returns the request
        /// </summary>
        [Fact]
        public async Task ConfirmRequest_ReturnsRequest()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";
            string path = Path.Combine(_expectedDataPath, "Request", "getRequest.json");
            RequestFE expectedResponse = Util.GetMockData<RequestFE>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"accessmanagement/api/v1/request/draft/confirm?party={party}&id={requestId}"));
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
        }

        /// <summary>
        ///     Test case: ConfirmRequest encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task ConfirmRequest_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"accessmanagement/api/v1/request/draft/confirm?party={party}&id={requestId}"));

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: ConfirmRequest encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task ConfirmRequest_HttpStatusException()
        {
            // Arrange - Triggers ThrowHttpStatusExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"accessmanagement/api/v1/request/draft/confirm?party={party}&id={requestId}"));

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: RejectRequest rejects a pending request
        ///     Expected: RejectRequest returns the request
        /// </summary>
        [Fact]
        public async Task RejectRequest_ReturnsRequest()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";
            string path = Path.Combine(_expectedDataPath, "Request", "getRequest.json");
            RequestFE expectedResponse = Util.GetMockData<RequestFE>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"accessmanagement/api/v1/request/received/reject?party={party}&id={requestId}"));
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
        }

        /// <summary>
        ///     Test case: RejectRequest encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task RejectRequest_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"accessmanagement/api/v1/request/received/reject?party={party}&id={requestId}"));

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: RejectRequest encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task RejectRequest_HttpStatusException()
        {
            // Arrange - Triggers ThrowHttpStatusExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"accessmanagement/api/v1/request/received/reject?party={party}&id={requestId}"));

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: ApproveRequest approves a pending request
        ///     Expected: ApproveRequest returns the request
        /// </summary>
        [Fact]
        public async Task ApproveRequest_ReturnsRequest()
        {
            // Arrange
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";
            string path = Path.Combine(_expectedDataPath, "Request", "getRequest.json");
            RequestFE expectedResponse = Util.GetMockData<RequestFE>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"accessmanagement/api/v1/request/received/approve?party={party}&id={requestId}"));
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
        }

        /// <summary>
        ///     Test case: ApproveRequest encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task ApproveRequest_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"accessmanagement/api/v1/request/received/approve?party={party}&id={requestId}"));

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: ApproveRequest encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task ApproveRequest_HttpStatusException()
        {
            // Arrange - Triggers ThrowHttpStatusExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"accessmanagement/api/v1/request/received/approve?party={party}&id={requestId}"));

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: ApproveRequestV2 approves a pending request with a selection of rights
        ///     Expected: Returns the request with the rights given and the status ApprovedWithAdjustments
        /// </summary>
        [Fact]
        public async Task ApproveRequestV2_WithRightKeys_ReturnsRequestWithApprovedRightKeys()
        {
            // Arrange
            string party = "feb51634-0042-4ab0-a9db-8705300141a6";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";
            List<string> rightKeys = ["read", "write"];

            // Act
            HttpResponseMessage httpResponse = await _client.PutAsJsonAsync($"accessmanagement/api/v1/request/v2/received/approve?party={party}&id={requestId}", rightKeys);
            string json = await httpResponse.Content.ReadAsStringAsync();
            RequestFE actualResponse = JsonSerializer.Deserialize<RequestFE>(json, JsonSerializerOptions.Web);

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal(Guid.Parse(requestId), actualResponse.Id);
            Assert.Equal(rightKeys, actualResponse.ApprovedRightKeys);
            Assert.Equal("ApprovedWithAdjustments", GetStatus(json));
        }

        /// <summary>
        ///     Test case: ApproveRequestV2 is called without a body
        ///     Expected: The request is approved as it was requested, with the status Approved
        /// </summary>
        [Fact]
        public async Task ApproveRequestV2_WithoutRightKeys_ReturnsApprovedRequest()
        {
            // Arrange
            string party = "feb51634-0042-4ab0-a9db-8705300141a6";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.PutAsync($"accessmanagement/api/v1/request/v2/received/approve?party={party}&id={requestId}", null);
            string json = await httpResponse.Content.ReadAsStringAsync();
            RequestFE actualResponse = JsonSerializer.Deserialize<RequestFE>(json, JsonSerializerOptions.Web);

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equal(Guid.Parse(requestId), actualResponse.Id);
            Assert.Null(actualResponse.ApprovedRightKeys);
            Assert.Equal("Approved", GetStatus(json));
        }

        /// <summary>
        ///     Test case: ApproveRequestV2 is given an empty selection of rights
        ///     Expected: Returns 400 without approving, since the request API would give everything that was requested
        /// </summary>
        [Fact]
        public async Task ApproveRequestV2_EmptyRightKeys_ReturnsValidationError()
        {
            // Arrange
            string party = "feb51634-0042-4ab0-a9db-8705300141a6";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.PutAsJsonAsync($"accessmanagement/api/v1/request/v2/received/approve?party={party}&id={requestId}", new List<string>());

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
            Assert.Contains("/rightKeys", await httpResponse.Content.ReadAsStringAsync());
        }

        /// <summary>
        ///     Test case: ApproveRequestV2 gets a validation error from the request API
        ///     Expected: Returns 400 with the validation error code
        /// </summary>
        [Theory]
        [InlineData("da45b77b-a068-4d53-b6be-0837cc9c5a3f", "unknown", "AM.VLD-00054")]
        [InlineData("da45b77b-a068-4d53-b6be-0837cc9c5a3f", "not-delegable-by-user", "AM.VLD-00056")]
        [InlineData("c0ffee00-0000-0000-0000-000000000003", "read", "AM.VLD-00036")]
        public async Task ApproveRequestV2_ValidationErrorFromBackend_ReturnsValidationError(string requestId, string rightKey, string expectedErrorCode)
        {
            // Arrange
            string party = "feb51634-0042-4ab0-a9db-8705300141a6";

            // Act
            HttpResponseMessage httpResponse = await _client.PutAsJsonAsync($"accessmanagement/api/v1/request/v2/received/approve?party={party}&id={requestId}", new List<string> { rightKey });

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
            Assert.Contains(expectedErrorCode, await httpResponse.Content.ReadAsStringAsync());
        }

        /// <summary>
        ///     Test case: ApproveRequestV2 encounters an unexpected internal error
        ///     Expected: Returns 500 Internal Server Error
        /// </summary>
        [Fact]
        public async Task ApproveRequestV2_InternalServerError()
        {
            // Arrange - Guid.Empty triggers ThrowExceptionIfTriggerParty in mock
            string party = "00000000-0000-0000-0000-000000000000";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.PutAsJsonAsync($"accessmanagement/api/v1/request/v2/received/approve?party={party}&id={requestId}", new List<string> { "read" });

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: ApproveRequestV2 encounters an HttpStatusException from the backend
        ///     Expected: Returns the status code from the exception (BadRequest)
        /// </summary>
        [Fact]
        public async Task ApproveRequestV2_HttpStatusException()
        {
            // Arrange - Triggers ThrowHttpStatusExceptionIfTriggerParty in mock
            string party = "11111111-1111-1111-1111-111111111111";
            string requestId = "da45b77b-a068-4d53-b6be-0837cc9c5a3f";

            // Act
            HttpResponseMessage httpResponse = await _client.PutAsJsonAsync($"accessmanagement/api/v1/request/v2/received/approve?party={party}&id={requestId}", new List<string> { "read" });

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///     Test case: GetSentRequests returns requests where the resource reference is null
        ///     Expected: GetSentRequests maps null resource to null resourceId in the FE model
        /// </summary>
        [Fact]
        public async Task GetSentRequests_NullResource_ReturnsNullResourceId()
        {
            // Arrange - 33333333 triggers null-resource mock data path
            string party = "33333333-3333-3333-3333-333333333333";
            string path = Path.Combine(_expectedDataPath, "Request", "getSentRequestsNullResource.json");
            IEnumerable<RequestFE> expectedResponse = Util.GetMockData<IEnumerable<RequestFE>>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent?party={party}");
            IEnumerable<RequestFE> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<RequestFE>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertCollections(expectedResponse.ToList(), actualResponse.ToList(), AssertionUtil.AssertEqual);
        }

        /// <summary>
        ///     Test case: CreatePackageRequest returns a package request where the package reference is null
        ///     Expected: CreatePackageRequest maps null package to null packageId in the FE model
        /// </summary>
        [Fact]
        public async Task CreatePackageRequest_NullPackage_ReturnsNullPackageId()
        {
            // Arrange - 33333333 triggers null-package mock data path
            string party = "33333333-3333-3333-3333-333333333333";
            string toParty = "feb51634-0042-4ab0-a9db-8705300141a6";
            string packageId = "urn:altinn:accesspackage:agriculture";
            string path = Path.Combine(_expectedDataPath, "Request", "getPackageRequestNullPackage.json");
            RequestFE expectedResponse = Util.GetMockData<RequestFE>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/request/package?party={party}&to={toParty}&package={packageId}", null);
            RequestFE actualResponse = await httpResponse.Content.ReadFromJsonAsync<RequestFE>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            AssertionUtil.AssertEqual(expectedResponse, actualResponse);
        }

        /// <summary>
        ///     Test case: GetReceivedRequests returns a mix of pending and handled requests
        ///     Expected: Pending and recently handled requests are kept, while handled requests older than one year are removed
        /// </summary>
        [Fact]
        public async Task GetReceivedRequests_FiltersOutHandledRequestsOlderThanOneYear()
        {
            // Arrange - 55555555 triggers a mix of pending, recently handled and old handled requests
            string party = "55555555-5555-5555-5555-555555555555";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received?party={party}");
            IEnumerable<RequestFE> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<RequestFE>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            List<Guid> returnedIds = actualResponse.Select(r => r.Id).ToList();
            Assert.Equal(2, returnedIds.Count);
            Assert.Contains(Guid.Parse("5a11ab1e-0000-0000-0000-000000000001"), returnedIds); // pending - kept regardless of age
            Assert.Contains(Guid.Parse("5a11ab1e-0000-0000-0000-000000000002"), returnedIds); // handled within the last year - kept
            Assert.DoesNotContain(Guid.Parse("5a11ab1e-0000-0000-0000-000000000003"), returnedIds); // approved > 1 year ago - removed
            Assert.DoesNotContain(Guid.Parse("5a11ab1e-0000-0000-0000-000000000004"), returnedIds); // rejected > 1 year ago - removed
        }

        /// <summary>
        ///     Test case: GetSentRequests returns a mix of pending and handled requests
        ///     Expected: Pending and recently handled requests are kept, while handled requests older than one year are removed
        /// </summary>
        [Fact]
        public async Task GetSentRequests_FiltersOutHandledRequestsOlderThanOneYear()
        {
            // Arrange - 55555555 triggers a mix of pending, recently handled and old handled requests
            string party = "55555555-5555-5555-5555-555555555555";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/sent?party={party}");
            IEnumerable<RequestFE> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<RequestFE>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            List<Guid> returnedIds = actualResponse.Select(r => r.Id).ToList();
            Assert.Equal(2, returnedIds.Count);
            Assert.Contains(Guid.Parse("5a11ab1e-0000-0000-0000-000000000001"), returnedIds); // pending - kept regardless of age
            Assert.Contains(Guid.Parse("5a11ab1e-0000-0000-0000-000000000002"), returnedIds); // handled within the last year - kept
            Assert.DoesNotContain(Guid.Parse("5a11ab1e-0000-0000-0000-000000000003"), returnedIds); // approved > 1 year ago - removed
            Assert.DoesNotContain(Guid.Parse("5a11ab1e-0000-0000-0000-000000000004"), returnedIds); // rejected > 1 year ago - removed
        }

        /// <summary>
        ///     Test case: GetEnrichedReceivedResourceRequests is queried for handled (approved/rejected) requests
        ///     Expected: Handled requests are enriched with the name of the party that handled them, and old handled requests are filtered out
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequests_EnrichesLastUpdatedByNameForHandledRequests()
        {
            // Arrange - 55555555 triggers a mix of pending, recently handled and old handled requests
            string party = "55555555-5555-5555-5555-555555555555";

            // Act - status=Approved marks the query as "handled", which enables handler-name enrichment
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/resource?party={party}&status=Approved");
            IEnumerable<EnrichedResourceRequest> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<EnrichedResourceRequest>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);

            // the recently handled request is enriched with the name of the party that handled it
            EnrichedResourceRequest recentHandled = actualResponse.Single(r => r.Id == Guid.Parse("5a11ab1e-0000-0000-0000-000000000002"));
            Assert.Equal("Sein Dyktig Mår", recentHandled.LastUpdatedByName);

            // handled requests older than one year are filtered out
            Assert.DoesNotContain(actualResponse, r => r.Id == Guid.Parse("5a11ab1e-0000-0000-0000-000000000003"));
            Assert.DoesNotContain(actualResponse, r => r.Id == Guid.Parse("5a11ab1e-0000-0000-0000-000000000004"));
        }

        /// <summary>
        ///     Test case: The access management API returns a request where LastUpdatedBy is null
        ///     Expected: The request still deserializes, and is returned without a handler name
        /// </summary>
        [Fact]
        public async Task GetEnrichedReceivedResourceRequests_HandlesNullLastUpdatedBy()
        {
            // Arrange - the received requests test data has lastUpdatedBy set to null
            string party = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string fromParty = "feb51634-0042-4ab0-a9db-8705300141a6";

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync($"accessmanagement/api/v1/request/received/resource?party={party}&from={fromParty}");
            IEnumerable<EnrichedResourceRequest> actualResponse = await httpResponse.Content.ReadFromJsonAsync<IEnumerable<EnrichedResourceRequest>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.All(actualResponse, r => Assert.Equal(string.Empty, r.LastUpdatedByName));
        }

        // Reads the status as it is written in the response, since a status that is not known here has no enum value to compare with
        private static string GetStatus(string json, Guid requestId)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.EnumerateArray()
                .Single(request => request.GetProperty("id").GetGuid() == requestId)
                .GetProperty("status").GetString();
        }

        // Reads the status of a response that holds one request
        private static string GetStatus(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.GetProperty("status").GetString();
        }
    }
}

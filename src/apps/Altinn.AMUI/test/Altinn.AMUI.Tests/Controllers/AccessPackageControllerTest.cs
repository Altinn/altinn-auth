using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Altinn.AMUI.Controllers;
using Altinn.AMUI.Core.Models;
using Altinn.AMUI.Core.Models.AccessPackage;
using Altinn.AMUI.Core.Models.AccessPackage.Frontend;
using Altinn.AMUI.Mocks.Utils;
using Altinn.AMUI.Tests.Utils;
using Altinn.Authorization.ProblemDetails;

namespace Altinn.AMUI.Tests.Controllers
{
    /// <summary>
    ///     Tests for AccessManagmet Resource metadata
    /// </summary>
    [Collection("AccessPackageController Tests")]
    public class AccessPackageControllerTest : IClassFixture<CustomWebApplicationFactory<AccessPackageController>>
    {
        private readonly HttpClient _client;
        private readonly CustomWebApplicationFactory<AccessPackageController> _factory;
        private readonly JsonSerializerOptions options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        private readonly string _expectedDataPath = "Data/ExpectedResults";

        /// <summary>
        ///     Constructor setting up factory, test client and dependencies
        /// </summary>
        /// <param name="factory">CustomWebApplicationFactory</param>
        public AccessPackageControllerTest(CustomWebApplicationFactory<AccessPackageController> factory)
        {
            _factory = factory;
            _client = SetupUtils.GetTestClient(factory);
            string token = PrincipalUtil.GetAccessToken("sbl.authorization");
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        /// <summary>
        ///     Test case: Search with empty input
        ///     Expected: Search returns all access packages
        /// </summary>
        [Fact]
        public async Task GetSearch_EmptySearch()
        {
            // Arrange
            List<AccessAreaFE> expectedResult = Util.GetMockData<List<AccessAreaFE>>(_expectedDataPath + "/AccessPackage/Search/emptySearch.json");

            // Act
            HttpResponseMessage response = await _client.GetAsync("accessmanagement/api/v1/accesspackage/search");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            List<AccessAreaFE> actualResources = JsonSerializer.Deserialize<List<AccessAreaFE>>(await response.Content.ReadAsStringAsync(), options);
            AssertionUtil.AssertCollections(expectedResult, actualResources, AssertionUtil.AssertEqual);
        }

        /// <summary>
        ///     Test case: Search with a set search string
        ///     Expected: Search returns all access packages matching search
        /// </summary>
        [Fact]
        public async Task GetSearch_withSearchString()
        {
            // Arrange
            string searchString = "skattegrunnlag"; // Will return only one package
            List<AccessAreaFE> expectedResult = Util.GetMockData<List<AccessAreaFE>>(_expectedDataPath + "/AccessPackage/Search/searchString_skattegrunnlag.json");

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/search?&searchString={searchString}");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            List<AccessAreaFE> actualResources = JsonSerializer.Deserialize<List<AccessAreaFE>>(await response.Content.ReadAsStringAsync(), options);
            AssertionUtil.AssertCollections(expectedResult, actualResources, AssertionUtil.AssertEqual);
        }

        /// <summary>
        ///     Test case: Search filtered on a service owner
        ///     Expected: Search returns only the access packages with resources from that service owner
        /// </summary>
        [Fact]
        public async Task GetSearch_WithResourceProviderCode()
        {
            // Act
            HttpResponseMessage response = await _client.GetAsync("accessmanagement/api/v1/accesspackage/search?resourceProviderCode=skd");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            List<AccessAreaFE> actualResources = JsonSerializer.Deserialize<List<AccessAreaFE>>(await response.Content.ReadAsStringAsync(), options);
            AccessPackageFE accessPackage = Assert.Single(Assert.Single(actualResources).AccessPackages);
            Assert.Equal("Regnskapsfører med signeringsrettighet", accessPackage.Name);
        }

        /// <summary>
        ///     Test case: Get all access packages for a valid right holder on behalf of a valid party 
        ///     Expected: Returns the right holders active access package delegations, sorted into the areas they belong to
        /// </summary>
        [Fact]
        public async Task GetDelegationsToRightHolder_ReturnsAccessPackages()
        {
            // Arrange
            string from = "cd35779b-b174-4ecc-bbef-ece13611be7f"; // Valid reportee
            string to = "167536b5-f8ed-4c5a-8f48-0279507e53ae"; // Valid user that has access package rights for the reportee
            string party = "cd35779b-b174-4ecc-bbef-ece13611be7f"; // Valid party, same as reportee
            Dictionary<Guid, List<PackagePermissionFE>> expectedResult = Util.GetMockData<Dictionary<Guid, List<PackagePermissionFE>>>(_expectedDataPath + $"/AccessPackage/GetDelegations/{to}.json");

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/delegations?to={to}&from={from}&party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            Dictionary<Guid, List<PackagePermissionFE>> actualResult = JsonSerializer.Deserialize<Dictionary<Guid, List<PackagePermissionFE>>>(await response.Content.ReadAsStringAsync(), options);

            Assert.True(new HashSet<Guid>(expectedResult.Keys).SetEquals(actualResult.Keys));
            foreach (Guid key in actualResult.Keys)
            {
                AssertionUtil.AssertCollections(expectedResult[key], actualResult[key], AssertionUtil.AssertEqual);
            }
        }

        /// <summary>
        ///     Test case: Get all access packages for a valid right holder on behalf of a valid party 
        ///     Expected: Returns the right holders active access package delegations, sorted into the areas they belong to
        /// </summary>
        [Fact]
        public async Task GetDelegationsToRightHolder_MultipleAccessToPackage()
        {

            // Arrange
            string from = "cd35779b-b174-4ecc-bbef-ece13611be7f"; // Valid reportee
            string to = "21cc8752-4801-490d-a6ab-ab3266a0f748"; // Valid user that has both inherited and delegated rights to a package
            string party = "cd35779b-b174-4ecc-bbef-ece13611be7f"; // Valid party, same as reportee
            Dictionary<Guid, List<PackagePermissionFE>> expectedResult = Util.GetMockData<Dictionary<Guid, List<PackagePermissionFE>>>(_expectedDataPath + $"/AccessPackage/GetDelegations/{to}.json");

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/delegations?to={to}&from={from}&party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Dictionary<Guid, List<PackagePermissionFE>> actualResult = JsonSerializer.Deserialize<Dictionary<Guid, List<PackagePermissionFE>>>(await response.Content.ReadAsStringAsync(), options);

            Assert.True(new HashSet<Guid>(expectedResult.Keys).SetEquals(actualResult.Keys));
            foreach (Guid key in actualResult.Keys)
            {
                AssertionUtil.AssertCollections(expectedResult[key], actualResult[key], AssertionUtil.AssertEqual);
            }
        }

        /// <summary>
        ///     Test case: The right owned is valid but has no access packages for the reportee party
        ///     Expected: Returns an empty Dictionary
        /// </summary>
        [Fact]
        public async Task GetDelegationsToRightHolder_RightHolderHasNoAccessPackages()
        {
            // Arrange
            string from = "cd35779b-b174-4ecc-bbef-ece13611be7f"; // Valid reportee
            string to = "26ca8b02-c455-4dc0-96be-f92864837ff9"; // Valid right holder that has no access package rights for the reportee
            string party = "cd35779b-b174-4ecc-bbef-ece13611be7f"; // Valid party, same as reportee

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/delegations?to={to}&from={from}&party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            Dictionary<Guid, List<PackagePermissionFE>> actualResult = JsonSerializer.Deserialize<Dictionary<Guid, List<PackagePermissionFE>>>(await response.Content.ReadAsStringAsync(), options);
            Assert.Empty(actualResult.Keys);
        }

        /// <summary>
        ///     Test case: Backend returns a non-successfull status code
        ///     Expected: Returns a non-successfull status
        /// </summary>
        [Fact]
        public async Task GetDelegationsToRightHolder_BackendHttpError()
        {
            // Arrange
            string from = "cd35779b-b174-4ecc-bbef-ece13611be7f"; // Valid reportee
            string to = "26ca8b02-c455-4dc0-96be-f92864800000"; // This right holder has no relationship to the party
            string party = "cd35779b-b174-4ecc-bbef-ece13611be7f"; // Valid party, same as reportee

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/delegations?to={to}&from={from}&party={party}");

            // Assert
            Assert.False(response.IsSuccessStatusCode);

        }

        /// <summary>
        ///     Test case: Unexpected exception thrown in the BFF
        ///     Expected: Returns a 500 error
        /// </summary>
        [Fact]
        public async Task GetDelegationsToRightHolder_UnexpectedException()
        {
            // Arrange
            string from = "********"; // Input that will trigger that a mocked unexpected exception is thrown
            string to = "26ca8b02-c455-4dc0-96be-f92864837ff9"; // Valid right holder that has no access package rights for the reportee
            string party = "cd35779b-b174-4ecc-bbef-ece13611be7f"; // Valid party, same as reportee

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/delegations?to={to}&from={from}&party={party}");

            // Assert
            Assert.False(response.IsSuccessStatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        }

        /// <summary>
        ///    Test case: Get single package permission for a valid package
        ///    Expected: Returns OK and some content
        /// </summary>
        [Fact]
        public async Task GetSinglePackagePermission_ReturnsOk_OnValidInput()
        {
            // Arrange
            string from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            string party = from;
            string packageId = "1dba50d6-f604-48e9-bd41-82321b13e85c";

            var expectedResult = Util.GetMockData<AccessPackageFE>(_expectedDataPath + $"/AccessPackage/GetSinglePackagePermissions/{from}.json");

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/permission/{packageId}?party={party}&from={from}");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var result = JsonSerializer.Deserialize<AccessPackageFE>(await response.Content.ReadAsStringAsync(), options);
            AssertionUtil.AssertEqual(expectedResult, result);
        }

        /// <summary>
        ///    Test case: Get single package permission for a non-existent package
        ///    Expected: Returns NoContent
        /// </summary>
        [Fact]
        public async Task GetSinglePackagePermission_ReturnsNoContent_When_PackageNoContent()
        {
            // Arrange
            string from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            string to = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string party = from;
            string packageId = "1dba50d6-f604-48e9-bd41-82321b13e857";

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/permission/{packageId}?party={party}&from={from}&to={to}");

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }


        /// <summary>
        ///    Test case: Get single package permission handles internal error
        ///    Expected: Returns InternalServerError
        /// </summary>
        [Fact]
        public async Task GetSinglePackagePermission_Handles_Error_Cases()
        {
            // Arrange
            string from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            string to = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            string party = from;
            string packageId = "d98ac728-d127-4a4c-96e1-738f856e5332"; // Triggers internal server error

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/permission/{packageId}?party={party}&from={from}&to={to}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }


        /// <summary>
        ///    Test case: Missing from and to query parameters
        ///    Expected: Returns BadRequest with explanatory message
        /// </summary>
        [Fact]
        public async Task GetSinglePackagePermission_MissingFromAndTo_ReturnsBadRequest()
        {
            // Arrange
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string party = "b0a79f3d-4cef-430a-9774-301b754e0f6f";
            string packageId = "9d2ec6e9-5148-4f47-9ae4-4536f6c9c1cb";

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/permission/{packageId}?party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("\"Either 'from' or 'to' query parameter must be provided.\"", await response.Content.ReadAsStringAsync());
        }

        [Theory]
        [InlineData("b0a79f3d-4cef-430a-9774-301b754e0f6f", null, null)]
        [InlineData("60fb3d5b-99c2-4df0-aa77-f3fca3bc5199", "", "")]
        public async Task GetDelegationsToRightHolder_MissingPartyAndFromOrTo_ReturnsBadRequest(string party, string from, string to)
        {
            /// Arrange
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/delegations?to={to}&from={from}&party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("\"Either 'from' or 'to' query parameter must be provided.\"", await response.Content.ReadAsStringAsync());
        }

        [Theory]
        [InlineData(null, "b0a79f3d-4cef-430a-9774-301b754e0f6f", "")]
        [InlineData("", "60fb3d5b-99c2-4df0-aa77-f3fca3bc5199", "")]
        [InlineData("", "b0a79f3d-4cef-430a-9774-301b754e0f6f", "60fb3d5b-99c2-4df0-aa77-f3fca3bc5199")]
        public async Task GetDelegationsToRightHolder_MissingPartyAndFromOrTo_ReturnsInvalidModelState(string party, string from, string to)
        {
            /// Arrange
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/delegations?to={to}&from={from}&party={party}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("The value '' is invalid", await response.Content.ReadAsStringAsync());
        }

        /// <summary>
        ///    Test case: RevokeAccessPackageAccess revokes the access package of a user
        ///    Expected: RevokeAccessPackageAccess returns 204 with an empty body on valid input, so the
        ///    downstream response (which carries the user's token) is never sent to the client
        /// </summary>
        [Fact]
        public async Task RevokeAccessPackageAccess_returns_no_content_on_valid_input()
        {
            // Arrange
            string from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            string to = "5c0656db-cf51-43a4-bd64-6a91c8caacfb";
            string party = from;
            string packageId = "fef4aac0-d227-4ef6-834b-cc2eb4b942ed";

            // Act
            HttpResponseMessage httpResponse = await _client.DeleteAsync($"accessmanagement/api/v1/accesspackage/delegations?party={party}&from={from}&to={to}&packageId={packageId}");

            // Assert
            Assert.Equal(HttpStatusCode.NoContent, httpResponse.StatusCode);
            Assert.Empty(await httpResponse.Content.ReadAsStringAsync());
        }

        /// <summary>
        ///  Test case: Call RevokeAccessPackageAccess with non-existent package
        ///  Expected: RevokeAccessPackageAccess returns unsuccessfull status code when revoke request fails
        /// </summary>
        [Fact]
        public async Task RevokeAccessPackageAccess_handles_error()
        {
            // Arrange
            string from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            string to = "5c0656db-cf51-43a4-bd64-6a91c8caacfb";
            string party = from;
            string packageId = "invalid_package_id";

            // Act
            HttpResponseMessage httpResponse = await _client.DeleteAsync($"accessmanagement/api/v1/accesspackage/delegations?party={party}&from={from}&to={to}&packageId={packageId}");

            // Assert
            Assert.False(httpResponse.IsSuccessStatusCode);
        }

        /// <summary>
        ///    Test case: Create a new access package delegation
        ///    Expected: Returns a 201 Created
        /// </summary>
        [Fact]
        public async Task CreateAccessPackageDelegation_ValidRequest_ReturnsCreated()
        {
            // Arrange
            var party = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var to = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            var packageId = "test_package_id";

            // Act
            HttpResponseMessage response = await _client.PostAsync($"accessmanagement/api/v1/accesspackage/delegations?party={party}&to={to}&from={from}&packageId={packageId}", null);

            // Assert
            response.EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        /// <summary>
        ///    Test case: Create a new access package delegation with invalid input
        ///    Expected: Returns a 500 internal server error
        /// </summary>
        [Fact]
        public async Task CreateAccessPackageDelegation_UnexpectedException()
        {
            // Arrange
            var party = Guid.Empty;
            var from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var to = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            var packageId = "test_package_id";

            // Act
            HttpResponseMessage response = await _client.PostAsync($"accessmanagement/api/v1/accesspackage/delegations?party={party}&to={to}&from={from}&packageId={packageId}", null);

            // Assert
            Assert.False(response.IsSuccessStatusCode);
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        ///    Test case: Create a new access package delegation that throws exception in backend
        ///    Expected: Returns a not successfull status code
        /// </summary>
        [Fact]
        public async Task CreateAccessPackageDelegation_BadRequestFromBackend()
        {
            // Arrange

            var party = "00000000-0000-0000-0000-000000000000";
            var from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var to = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            var packageId = "test_package_id";

            // Act
            HttpResponseMessage response = await _client.PostAsync($"accessmanagement/api/v1/accesspackage/delegations?party={party}&to={to}&from={from}&packageId={packageId}", null);

            // Assert
            Assert.False(response.IsSuccessStatusCode);
        }


        /// <summary>
        ///    Test case: Create a new access package delegation that fails validation in backend
        ///    Expected: Returns a not validation error code
        /// </summary>
        [Fact]
        public async Task CreateAccessPackageDelegation_ValidationErrorFromBackend()
        {
            // Arrange
            var party = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var to = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            var packageId = "fails_with_validation_error_00002";

            // Act
            HttpResponseMessage response = await _client.PostAsync($"accessmanagement/api/v1/accesspackage/delegations?party={party}&to={to}&from={from}&packageId={packageId}", null);

            // Assert
            var result = await response.Content.ReadAsStringAsync();
            AltinnProblemDetails problemDetails = JsonSerializer.Deserialize<AltinnProblemDetails>(result, options);

            Assert.False(response.IsSuccessStatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal(400, problemDetails.Status);
            Assert.Equal("AM.VLD-00002", problemDetails.Detail);
        }

        /// <summary>
        ///    Test case: Create a new access package delegation that fails validation in backend with unsupported unit type
        ///    Expected: Returns validation error code AM.VLD-00028 and mapped problem detail
        /// </summary>
        [Fact]
        public async Task CreateAccessPackageDelegation_InvalidUnitTypeValidationErrorFromBackend()
        {
            // Arrange
            var party = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var to = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            var packageId = "fails_with_validation_error_00028";

            // Act
            HttpResponseMessage response = await _client.PostAsync($"accessmanagement/api/v1/accesspackage/delegations?party={party}&to={to}&from={from}&packageId={packageId}", null);

            // Assert
            var result = await response.Content.ReadAsStringAsync();
            AltinnProblemDetails problemDetails = JsonSerializer.Deserialize<AltinnProblemDetails>(result, options);

            Assert.False(response.IsSuccessStatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal(400, problemDetails.Status);
            Assert.Equal("AM.VLD-00028", problemDetails.Detail);
            Assert.Equal("Validation error (Cannot delegate to the selected unit type.)", problemDetails.Title);
        }

        /// <summary>
        ///    Test case: Create a new access package delegation that fails validation in backend
        ///    Expected: Returns a not validation error code
        /// </summary>
        [Fact]
        public async Task CreateAccessPackageDelegation_UnhandledValidationErrorFromBackend()
        {
            // Arrange
            var party = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var to = "167536b5-f8ed-4c5a-8f48-0279507e53ae";
            var packageId = "fails_with_validation_error_00003";

            // Act
            HttpResponseMessage response = await _client.PostAsync($"accessmanagement/api/v1/accesspackage/delegations?party={party}&to={to}&from={from}&packageId={packageId}", null);

            // Assert
            var result = await response.Content.ReadAsStringAsync();
            AltinnProblemDetails problemDetails = JsonSerializer.Deserialize<AltinnProblemDetails>(result, options);

            Assert.False(response.IsSuccessStatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal(400, problemDetails.Status);
            Assert.Null(problemDetails.Detail);
        }


        /// <summary>
        ///    Test case: Create a new access package delegation that throws exception in backend
        ///    Expected: Returns a not successfull status code
        /// </summary>
        [Fact]
        public async Task CreateAccessPackageDelegation_BadRequestFromBFF()
        {
            // Arrange

            var party = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var from = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            int to = 0;
            var packageId = string.Empty;

            // Act
            HttpResponseMessage response = await _client.PostAsync($"accessmanagement/api/v1/accesspackage/delegations?party={party}&to={to}&from={from}&packageId={packageId}", null);

            // Assert
            Assert.False(response.IsSuccessStatusCode);
        }

        /// <summary>
        ///    Test case: Delegation check returns list
        ///    Expected: Returns 200 OK and non-empty list with mixed results
        /// </summary>
        [Fact]
        public async Task PackageDelegationCheck_ReturnsList()
        {
            // Arrange
            string reporteeUuid = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var expectedResult = Util.GetMockData<List<DelegationCheck>>(_expectedDataPath + "/AccessPackage/DelegationCheck/DelegationCheck.json");

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/delegationcheck?party={reporteeUuid}");
            var resString = await response.Content.ReadAsStringAsync();
            List<DelegationCheck> actualResult = JsonSerializer.Deserialize<List<DelegationCheck>>(resString, options);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            AssertionUtil.AssertCollections(expectedResult, actualResult, AssertionUtil.AssertEqual);
        }

        /// <summary>
        ///    Test case: Delegation check backend error
        ///    Expected: Returns 500 from controller
        /// </summary>
        [Fact]
        public async Task PackageDelegationCheck_BackendError()
        {
            // Arrange: special party triggers error in mock
            string reporteeUuid = "00000000-0000-0000-0000-00000000DEAD";

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/delegationcheck?party={reporteeUuid}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        /// <summary>
        ///    Test case: Delegation check with invalid GUID for party
        ///    Expected: Returns 400 BadRequest with model state errors (BadRequest(ModelState))
        /// </summary>
        [Fact]
        public async Task PackageDelegationCheck_InvalidGuid_ReturnsBadRequest()
        {
            // Arrange: invalid GUID value triggers model binding error
            string reporteeUuid = "not-a-guid";

            // Act
            HttpResponseMessage response = await _client.GetAsync($"accessmanagement/api/v1/accesspackage/delegationcheck?party={reporteeUuid}");
            string content = await response.Content.ReadAsStringAsync();

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("not-a-guid", content);
        }
    }
}

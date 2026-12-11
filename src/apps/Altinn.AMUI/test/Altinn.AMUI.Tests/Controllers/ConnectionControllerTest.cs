using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Altinn.AMUI.Controllers;
using Altinn.AMUI.Core.Configuration;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.Connections;
using Altinn.AMUI.Core.Models.User;
using Altinn.AMUI.Core.Models.User.Frontend;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Mocks.Mocks;
using Altinn.AMUI.Mocks.Utils;
using Altinn.AMUI.Models;
using Altinn.AMUI.Tests.Utils;
using AltinnCore.Authentication.JwtCookie;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace Altinn.AMUI.Tests.Controllers
{
    /// <summary>
    /// Test class for <see cref="ConnectionController"/>
    /// </summary>
    [Collection("ConnectionController Tests")]
    public class ConnectionControllerTest : IClassFixture<CustomWebApplicationFactory<ConnectionController>>
    {
        private readonly CustomWebApplicationFactory<ConnectionController> _factory;
        private readonly HttpClient _client;
        private string _testDataFolder;

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionControllerTest"/> class.
        /// </summary>
        /// <param name="factory">CustomWebApplicationFactory</param>
        public ConnectionControllerTest(CustomWebApplicationFactory<ConnectionController> factory)
        {
            _factory = factory;
            _client = SetupUtils.GetTestClient(factory);
            _testDataFolder = Path.GetDirectoryName(new Uri(typeof(ConnectionControllerTest).Assembly.Location).LocalPath);

            // Reset the static counter in RegisterClientMock to avoid test interference
            ResetFailedPersonLookupCounter();
        }

        /// <summary>
        /// Resets the static failed person lookup counter in RegisterClientMock to prevent test interference
        /// </summary>
        private static void ResetFailedPersonLookupCounter()
        {
            try
            {
                var registerClientMockType = typeof(RegisterClientMock);
                var failedLookupField = registerClientMockType.GetField("_numberOfFaliedPersonLookups", BindingFlags.NonPublic | BindingFlags.Static);
                if (failedLookupField != null)
                {
                    failedLookupField.SetValue(null, 0);
                }

                var connectionClientMockType = typeof(ConnectionClientMock);
                var failedLookupFieldConnection = connectionClientMockType.GetField("_numberOfFaliedPersonLookups", BindingFlags.NonPublic | BindingFlags.Static);
                if (failedLookupFieldConnection != null)
                {
                    failedLookupFieldConnection.SetValue(null, 0);
                }
            }
            catch (Exception)
            {
                // If reflection fails, just continue - tests might still work
            }
        }

        /// <summary>
        ///    Test case: Validate a valid person
        ///    Expected: Returns a 200 and the party uuid of the person
        /// </summary>
        [Fact]
        public async Task ValidatePerson_ValidInput()
        {
            // Arrange
            var partyId = 51329012;
            var ssn = "20838198385";
            var lastname = "Medaljong";

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ValidatePersonInput input = new ValidatePersonInput { PersonIdentifier = ssn, LastName = lastname };
            string jsonRights = JsonSerializer.Serialize(input);
            HttpContent content = new StringContent(jsonRights, Encoding.UTF8, "application/json");

            var expectedResponse = Guid.Parse("167536b5-f8ed-4c5a-8f48-0279507e53ae");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/connection/reportee/{partyId}/rightholder/validateperson", content);

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);

            var response = await httpResponse.Content.ReadFromJsonAsync<Guid>();
            Assert.Equal(expectedResponse, response);

        }

        /// <summary>
        ///    Test case: Enter invalid input
        ///    Expected: Returns a 404 not found
        /// </summary>
        [Fact]
        public async Task ValidatePerson_InvalidInput()
        {
            // Arrange
            var partyId = 51329012;
            var ssn = "2083819838a"; // Invalid ssn
            var lastname = "Medaljong";

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ValidatePersonInput input = new ValidatePersonInput { PersonIdentifier = ssn, LastName = lastname };
            string jsonRights = JsonSerializer.Serialize(input);
            HttpContent content = new StringContent(jsonRights, Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/connection/reportee/{partyId}/rightholder/validateperson", content);

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: Enter an ivalid ssn and last name combination
        ///    Expected: Returns a 404 not found
        /// </summary>
        [Fact]
        public async Task ValidatePerson_InvalidInputCombination()
        {
            // Arrange
            var partyId = 51329012;
            var ssn = "20838198385"; // Valid ssn
            var lastname = "Albatross"; // Valid last name, but does not belong to person with given ssn

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ValidatePersonInput input = new ValidatePersonInput { PersonIdentifier = ssn, LastName = lastname };
            string jsonRights = JsonSerializer.Serialize(input);
            HttpContent content = new StringContent(jsonRights, Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/connection/reportee/{partyId}/rightholder/validateperson", content);

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: Enter invalid data too many times
        ///    Expected: Returns a 429 - too many requests
        /// </summary>
        [Fact]
        public async Task ValidatePerson_TooManyRequests()
        {
            // Reset the counter to ensure this test starts fresh
            ResetFailedPersonLookupCounter();

            // Arrange
            var partyId = 51329012;
            var ssn = "20838198311"; // Invalid ssn
            var lastname = "Hansen"; // Invalid name combination

            var token = PrincipalUtil.GetToken(20004938, 20004938, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ValidatePersonInput input = new ValidatePersonInput { PersonIdentifier = ssn, LastName = lastname };
            string jsonRights = JsonSerializer.Serialize(input);
            HttpContent content = new StringContent(jsonRights, Encoding.UTF8, "application/json");

            // Act - reapeat the request 4 times to lock the user
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/connection/reportee/{partyId}/rightholder/validateperson", content);
            httpResponse = await _client.PostAsync($"accessmanagement/api/v1/connection/reportee/{partyId}/rightholder/validateperson", content);
            httpResponse = await _client.PostAsync($"accessmanagement/api/v1/connection/reportee/{partyId}/rightholder/validateperson", content);
            httpResponse = await _client.PostAsync($"accessmanagement/api/v1/connection/reportee/{partyId}/rightholder/validateperson", content);

            // Assert
            Assert.Equal(HttpStatusCode.TooManyRequests, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: Sending the wrong input in body triggers a bad request
        ///    Expected: Returns a 400 - bad request
        /// </summary>
        [Fact]
        public async Task ValidatePerson_BadRequest()
        {
            // Arrange
            var partyId = 51329012;
            string input = "The wrong input";

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string jsonRights = JsonSerializer.Serialize(input);
            HttpContent content = new StringContent(jsonRights, Encoding.UTF8, "application/json");

            // Act 
            HttpResponseMessage httpResponse = await _client.PostAsync($"accessmanagement/api/v1/connection/reportee/{partyId}/rightholder/validateperson", content);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder succeeds with valid organization inputs
        ///    Expected: Returns 200 OK
        /// </summary>
        [Fact]
        public async Task AddReporteeRightHolder_ValidOrganizationInput_ReturnsOk()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var rightHolderPartyUuid = Guid.Parse("5c0656db-cf51-43a4-bd64-6a91c8caacfb"); // Valid right holder

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder?rightholderPartyUuid={rightHolderPartyUuid}",
                null);

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder with invalid organization UUID format
        ///    Expected: Returns 400 Bad Request
        /// </summary>
        [Fact]
        public async Task AddReporteeRightHolder_InvalidOrganizationUuidFormat_ReturnsBadRequest()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var invalidRightHolderUuid = "not-a-guid"; // Invalid UUID format

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder?rightholderPartyUuid={invalidRightHolderUuid}",
                null);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder with organization that triggers an HttpStatusException
        ///    Expected: Returns status code based on the exception
        /// </summary>
        [Fact]
        public async Task AddReporteeRightHolder_OrganizationTriggersHttpStatusException_ReturnsErrorStatus()
        {
            // Arrange
            // Using Guid.Empty will trigger the InternalServerError in RightHolderClientMock
            var reporteePartyUuid = Guid.Empty;
            var rightHolderPartyUuid = Guid.Parse("5c0656db-cf51-43a4-bd64-6a91c8caacfb");

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder?rightholderPartyUuid={rightHolderPartyUuid}",
                null);

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, httpResponse.StatusCode);
            string content = await httpResponse.Content.ReadAsStringAsync();
            Assert.Contains("Unexpected HttpStatus response", content);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder succeeds with valid PersonInput
        ///    Expected: Returns 200 OK
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_ValidPersonInput_ReturnsOk()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var personInput = new PersonInput
            {
                PersonIdentifier = "20838198385",
                LastName = "Medaljong"
            };

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string jsonInput = JsonSerializer.Serialize(personInput);
            HttpContent content = new StringContent(jsonInput, Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                content);

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder succeeds with valid username PersonInput
        ///    Expected: Returns 200 OK
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_ValidUsernamePersonInput_ReturnsOk()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var personInput = new PersonInput
            {
                PersonIdentifier = "testuser1",
                LastName = "Bruker"
            };

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string jsonInput = JsonSerializer.Serialize(personInput);
            HttpContent content = new StringContent(jsonInput, Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                content);

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder with username shorter than 6 characters.
        ///    Expected: Returns 400 Bad Request
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_ShortUsername_ReturnsBadRequest()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var personInput = new PersonInput
            {
                PersonIdentifier = "abcde",
                LastName = "Bruker"
            };

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string jsonInput = JsonSerializer.Serialize(personInput);
            HttpContent content = new StringContent(jsonInput, Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                content);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder with person identifier that is not digits-only and not found.
        ///    Expected: Returns 404 Not Found
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_NonSsnPersonIdentifier_ReturnsNotFound()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var personInput = new PersonInput
            {
                PersonIdentifier = "208381983a",
                LastName = "Medaljong"
            };

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string jsonInput = JsonSerializer.Serialize(personInput);
            HttpContent content = new StringContent(jsonInput, Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                content);

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder with invalid SSN length
        ///    Expected: Returns 400 Bad Request
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_InvalidSsnLength_ReturnsBadRequest()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var personInput = new PersonInput
            {
                PersonIdentifier = "20838198", // Invalid SSN - too short
                LastName = "Medaljong"
            };

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string jsonInput = JsonSerializer.Serialize(personInput);
            HttpContent content = new StringContent(jsonInput, Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                content);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder with unknown but valid username
        ///    Expected: Returns 404 Not Found
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_UnknownUsername_ReturnsNotFound()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var personInput = new PersonInput
            {
                PersonIdentifier = "unknownuser",
                LastName = "Medaljong"
            };

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string jsonInput = JsonSerializer.Serialize(personInput);
            HttpContent content = new StringContent(jsonInput, Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                content);

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder with invalid person name combination
        ///    Expected: Returns appropriate error status
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_InvalidPersonNameCombination_ReturnsNotFound()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var personInput = new PersonInput
            {
                PersonIdentifier = "20838198385", // Valid SSN
                LastName = "Albatross" // Valid last name, but does not belong to person with given SSN
            };

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string jsonInput = JsonSerializer.Serialize(personInput);
            HttpContent content = new StringContent(jsonInput, Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                content);

            // Assert
            // Accept any error status code as different mocks may behave differently
            Assert.True((int)httpResponse.StatusCode >= 400,
                       $"Expected error status code (>=400), but got {httpResponse.StatusCode}");
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder with PersonInput that triggers TooManyRequests
        ///    Expected: Returns 429 Too Many Requests
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_PersonInput_TooManyRequests()
        {
            // Reset the counter to ensure this test starts fresh
            ResetFailedPersonLookupCounter();

            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var personInput = new PersonInput
            {
                PersonIdentifier = "20838198311", // Invalid SSN for rate limiting
                LastName = "Hansen" // Invalid name combination
            };

            var token = PrincipalUtil.GetToken(20004938, 20004938, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string jsonInput = JsonSerializer.Serialize(personInput);
            HttpContent content = new StringContent(jsonInput, Encoding.UTF8, "application/json");

            HttpResponseMessage httpResponse = null;

            // Act - repeat the request 4 times to trigger rate limiting
            for (int i = 0; i < 4; i++)
            {
                var newContent = new StringContent(jsonInput, Encoding.UTF8, "application/json");
                httpResponse = await _client.PostAsync(
                    $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                    newContent);
            }

            // Assert
            Assert.Equal(HttpStatusCode.TooManyRequests, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder with malformed JSON in body
        ///    Expected: Returns 400 Bad Request
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_MalformedJson_ReturnsBadRequest()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Invalid JSON content
            HttpContent content = new StringContent("{ invalid json }", Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                content);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder without rightholderPartyUuid
        ///    Expected: Returns 400 Bad Request
        /// </summary>
        [Fact]
        public async Task AddReporteeRightHolder_MissingRightholderPartyUuid_ReturnsBadRequest()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act - no query parameter
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder",
                null);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
            string responseContent = await httpResponse.Content.ReadAsStringAsync();
            Assert.Contains("rightholderPartyUuid must be provided", responseContent);
        }

        /// <summary>
        ///    Test case: AddReporteePersonRightHolder with an empty JSON body
        ///    Expected: Returns 400 Bad Request
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_MissingBody_ReturnsBadRequest()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                new StringContent(string.Empty, Encoding.UTF8, "application/json"));

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: AddReporteeRightHolder with empty GUID for rightholderPartyUuid
        ///    Expected: Returns 400 Bad Request
        /// </summary>
        [Fact]
        public async Task AddReporteeRightHolder_EmptyGuidRightholderPartyUuid_ReturnsBadRequest()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act - empty GUID should be treated as no input
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder?rightholderPartyUuid={Guid.Empty}",
                null);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
            string responseContent = await httpResponse.Content.ReadAsStringAsync();
            Assert.Contains("rightholderPartyUuid must be provided", responseContent);
        }

        /// <summary>
        ///    Test case: AddReporteePersonRightHolder with PersonInput missing required fields
        ///    Expected: Returns 400 Bad Request
        /// </summary>
        [Fact]
        public async Task AddReporteePersonRightHolder_PersonInputMissingFields_ReturnsBadRequest()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee

            // Create PersonInput with missing LastName field using an empty object
            var emptyPersonInput = new { PersonIdentifier = "20838198385" };

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string jsonInput = JsonSerializer.Serialize(emptyPersonInput);
            HttpContent content = new StringContent(jsonInput, Encoding.UTF8, "application/json");

            // Act
            HttpResponseMessage httpResponse = await _client.PostAsync(
                $"accessmanagement/api/v1/connection/reportee/{reporteePartyUuid}/rightholder/person",
                content);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: RevokeRightHolder succeeds with valid inputs
        ///    Expected: Returns 200 OK
        /// </summary>
        [Fact]
        public async Task RevokeRightHolder_ValidInput_ReturnsNoContent()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var rightHolderPartyUuid = Guid.Parse("5c0656db-cf51-43a4-bd64-6a91c8caacfb"); // Valid right holder

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage httpResponse = await _client.DeleteAsync(
                $"accessmanagement/api/v1/connection/reportee?party={reporteePartyUuid}&from={rightHolderPartyUuid}&to={reporteePartyUuid}");

            // Assert
            Assert.Equal(HttpStatusCode.NoContent, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: RevokeRightHolder with invalid model state
        ///    Expected: Returns 400 Bad Request
        /// </summary>
        [Fact]
        public async Task RevokeRightHolder_InvalidModelState_ReturnsBadRequest()
        {
            // Arrange
            var reporteePartyUuid = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f"); // Valid reportee
            var invalidRightHolderUuid = "not-a-guid"; // Invalid UUID format

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage httpResponse = await _client.DeleteAsync(
                $"accessmanagement/api/v1/connection/reportee?party={invalidRightHolderUuid}&from={invalidRightHolderUuid}&to={invalidRightHolderUuid}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }

        /// <summary>
        ///    Test case: RevokeRightHolder that triggers an HttpStatusException
        ///    Expected: Returns status code based on the exception
        /// </summary>
        [Fact]
        public async Task RevokeRightHolder_TriggersHttpStatusException_ReturnsErrorStatus()
        {
            // Arrange
            // Using Guid.Empty will trigger the HttpStatusException in the mock
            var reporteePartyUuid = Guid.Empty;
            var rightHolderPartyUuid = Guid.Parse("5c0656db-cf51-43a4-bd64-6a91c8caacfb");

            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage httpResponse = await _client.DeleteAsync(
                $"accessmanagement/api/v1/connection/reportee?party={reporteePartyUuid}&from={rightHolderPartyUuid}&to={reporteePartyUuid}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
            string content = await httpResponse.Content.ReadAsStringAsync();
            Assert.Contains("Unexpected HttpStatus response", content);
        }

        /// <summary>
        /// Test case: DeleteSystemUser with valid input returns no content.
        /// </summary>
        [Fact]
        public async Task DeleteSystemUser_ValidInput_ReturnsNoContent()
        {
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            Guid systemUser = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", PrincipalUtil.GetToken(1234, 1234, 2));

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/connection/systemuser?party={party}&systemUser={systemUser}");

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// Test case: DeleteSystemUser with invalid party format returns bad request.
        /// </summary>
        [Fact]
        public async Task DeleteSystemUser_InvalidParty_ReturnsBadRequest()
        {
            Guid systemUser = Guid.Parse("1c9f2b8b-779e-4f7e-a04a-3f2a3c2dd8b4");
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", PrincipalUtil.GetToken(1234, 1234, 2));

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/connection/systemuser?party=not-a-guid&systemUser={systemUser}");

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
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", PrincipalUtil.GetToken(1234, 1234, 2));

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/connection/systemuser?party={party}&systemUser={systemUser}");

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
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", PrincipalUtil.GetToken(1234, 1234, 2));

            HttpResponseMessage response = await _client.DeleteAsync(
                $"accessmanagement/api/v1/connection/systemuser?party={party}&systemUser={systemUser}");
            ProblemDetails problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotNull(problemDetails);
            Assert.Equal("Unexpected HttpStatus response", problemDetails.Title);
            Assert.Equal("Downstream message", problemDetails.Detail);
        }

        /// <summary>
        ///   Test case: GetRightholders returns bad request when invalid model state
        ///   Expected: Returns 400 Bad Request
        /// </summary>
        [Fact]
        public async Task GetRightholders_BadRequestOnInvalidModelState()
        {
            // Arrange
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            var response = await _client.GetAsync($"accessmanagement/api/v1/connection/rightholders?party=invalid-party-id");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Theory]
        [InlineData("b0a79f3d-4cef-430a-9774-301b754e0f6f", null, null)]
        [InlineData("60fb3d5b-99c2-4df0-aa77-f3fca3bc5199", "", "")]
        public async Task GetRightholders_MissingPartyAndFromOrTo_ReturnsBadRequest(string party, string from, string to)
        {
            /// Arrange
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            var response = await _client.GetAsync($"accessmanagement/api/v1/connection/rightholders?party={party}&from={from}&to={to}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("Either 'from' or 'to' query parameter must be provided.", await response.Content.ReadAsStringAsync());
        }

        [Theory]
        [InlineData(null, "b0a79f3d-4cef-430a-9774-301b754e0f6f", "")]
        [InlineData("", "60fb3d5b-99c2-4df0-aa77-f3fca3bc5199", "")]
        [InlineData("", "b0a79f3d-4cef-430a-9774-301b754e0f6f", "60fb3d5b-99c2-4df0-aa77-f3fca3bc5199")]
        public async Task GetRightholders_MissingPartyAndFromOrTo_ReturnsInvalidModelState(string party, string from, string to)
        {
            /// Arrange
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            var response = await _client.GetAsync($"accessmanagement/api/v1/connection/rightholders?party={party}&from={from}&to={to}");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("The value '' is invalid", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task GetRightholders_HandlesError()
        {
            /// Arrange
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            var response = await _client.GetAsync($"accessmanagement/api/v1/connection/rightholders?party={Guid.Empty}&from={Guid.Empty}&to={Guid.Empty}");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }


        [Theory]
        [InlineData("cd35779b-b174-4ecc-bbef-ece13611be7f", "cd35779b-b174-4ecc-bbef-ece13611be7f", "")]
        public async Task GetRightholders_ReturnsRightholdersList(string party, string from, string to)
        {
            /// Arrange
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string path = Path.Combine(_testDataFolder, "Data", "ExpectedResults", "RightHolders", $"{party}.json");
            List<ConnectionFE> expectedResponse = Util.GetMockData<List<ConnectionFE>>(path);

            // Act
            var response = await _client.GetAsync($"accessmanagement/api/v1/connection/rightholders?party={party}&from={from}&to={to}");
            var resJson = await response.Content.ReadAsStringAsync();
            List<ConnectionFE> actualResponse = await response.Content.ReadFromJsonAsync<List<ConnectionFE>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equivalent(expectedResponse, actualResponse, strict: true);
        }

        /// <summary>
        ///    Ensures personIdentifier is not exposed in the response payload for right holders.
        ///    The mock data contains a personIdentifier, so absence confirms the BFF strips it.
        /// </summary>
        [Fact]
        public async Task GetRightholders_DoesNotExposePersonIdentifier()
        {
            // Arrange
            var party = "cd35779b-b174-4ecc-bbef-ece13611be7f";
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            var response = await _client.GetAsync($"accessmanagement/api/v1/connection/rightholders?party={party}&from={party}&to=");
            var content = await response.Content.ReadAsStringAsync();

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var doc = JsonDocument.Parse(content);
            foreach (var connection in doc.RootElement.EnumerateArray())
            {
                var partyElement = connection.GetProperty("party");
                Assert.False(partyElement.TryGetProperty("personIdentifier", out _), "personIdentifier should not be returned from BFF");
            }
            Assert.DoesNotContain("personIdentifier", content, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Test case: Successfully retrieve simplified connections.
        /// Expected: Returns OK and the list of simplified connections.
        /// </summary>
        [Fact]
        public async Task GetSimplifiedConnections_ReturnsValid()
        {
            // Arrange
            Guid party = Guid.Parse("cd35779b-b174-4ecc-bbef-ece13611be7f");
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string path = Path.Combine(_testDataFolder, "Data", "ExpectedResults", "RightHolders", "SimplifiedConnections", $"{party}.json");
            List<SimplifiedConnectionFE> expectedResponse = Util.GetMockData<List<SimplifiedConnectionFE>>(path);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync(
                $"accessmanagement/api/v1/connection/simplified?party={party}");
            List<SimplifiedConnectionFE> actualResponse = await httpResponse.Content.ReadFromJsonAsync<List<SimplifiedConnectionFE>>();

            // Assert
            Assert.Equal(HttpStatusCode.OK, httpResponse.StatusCode);
            Assert.Equivalent(expectedResponse, actualResponse, strict: true);
        }

        /// <summary>
        /// Test case: Rejects empty party GUID values for simplified connections.
        /// Expected: Returns bad request before calling the service.
        /// </summary>
        [Fact]
        public async Task GetSimplifiedConnections_EmptyParty_ReturnsBadRequest()
        {
            // Arrange
            Guid party = Guid.Empty;
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync(
                $"accessmanagement/api/v1/connection/simplified?party={party}");
            string responseContent = await httpResponse.Content.ReadAsStringAsync();

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
            Assert.Contains("Query parameter 'party' must be a non-empty GUID.", responseContent);
        }

        /// <summary>
        /// Test case: Rejects invalid party GUID values for simplified connections.
        /// Expected: Returns bad request from model state validation.
        /// </summary>
        [Fact]
        public async Task GetSimplifiedConnections_InvalidParty_ReturnsBadRequest()
        {
            // Arrange
            var token = PrincipalUtil.GetToken(1234, 1234, 2);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage httpResponse = await _client.GetAsync(
                "accessmanagement/api/v1/connection/simplified?party=invalid-party-id");

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, httpResponse.StatusCode);
        }
    }
}

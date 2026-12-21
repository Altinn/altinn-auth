using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Altinn.Authorization.Tests.Fixtures;
using Altinn.Authorization.Tests.Util;
using Altinn.Platform.Authorization.Services.Interface;
using Altinn.Platform.Register.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Altinn.Authorization.Tests.Integration
{
    [IntegrationTest]
    public class PartiesControllerTest : IClassFixture<AuthorizationApiFixture>
    {
        private readonly AuthorizationApiFixture _fixture;
        private readonly HttpClient _client;

        public PartiesControllerTest(AuthorizationApiFixture fixture)
        {
            _fixture = fixture;
            _client = fixture.BuildClient();
        }

        /// <summary>
        /// Test case: Get the party list for the authenticated user.
        /// Expected: Should return status code 200 OK with a non-null party list.
        /// </summary>
        [Fact]
        public async Task GetPartyList_AsAuthenticatedUser_Returns200WithPartyList()
        {
            // Arrange
            string token = PrincipalUtil.GetToken(20000490, 4);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage response = await _client.GetAsync("authorization/api/v1/parties?userid=20000490", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var partiesList = await response.Content.ReadFromJsonAsync<List<Party>>(cancellationToken: TestContext.Current.CancellationToken);
            Assert.NotNull(partiesList);
        }

        /// <summary>
        /// Test case: Get the party list without specifying user id
        /// Expected: Should return 404 NotFound.
        /// </summary>
        [Fact]
        public async Task GetPartyList_WithoutUserQuery_Returns404ForMissingUserQuery()
        {
            // Arrange
            string token = PrincipalUtil.GetToken(20000490, 4);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage response = await _client.GetAsync("authorization/api/v1/parties", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        /// <summary>
        /// Test case: Get the party list for a user not equal to the logged in user.
        /// Expected: Should return 403 Forbidden.
        /// </summary>
        [Fact]
        public async Task GetPartyList_NotAsAuthenticatedUser_Returns403ForNonAuthenticatedUser()
        {
            // Arrange
            string token = PrincipalUtil.GetToken(20000490, 4);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage response = await _client.GetAsync("authorization/api/v1/parties?userid=1337", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        /// <summary>
        /// Test case: Validate a party in the list of the authenticated user
        /// Expected: Should return status code 200 OK with body: true
        /// </summary>
        [Fact]
        public async Task ValidateParty_AsAuthenticatedUser_ValidParty_True()
        {
            // Arrange
            string token = PrincipalUtil.GetToken(20000490, 4);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage response = await _client.GetAsync("authorization/api/v1/parties/50002598/validate?userid=20000490", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(await response.Content.ReadFromJsonAsync<bool>(cancellationToken: TestContext.Current.CancellationToken));
        }

        /// <summary>
        /// Test case: Validate a subunit party in the list of the authenticated user
        /// Expected: Should return status code 200 OK with body: true
        /// </summary>
        [Fact]
        public async Task ValidateParty_AsAuthenticatedUser_ValidPartySubUnit_True()
        {
            // Arrange
            string token = PrincipalUtil.GetToken(20000490, 4);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage response = await _client.GetAsync("authorization/api/v1/parties/50074838/validate?userid=20000490", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(await response.Content.ReadFromJsonAsync<bool>(cancellationToken: TestContext.Current.CancellationToken));
        }

        /// <summary>
        /// Test case: Validate a party NOT in the list of the authenticated user
        /// Expected: Should return status code 200 OK with body: false
        /// </summary>
        [Fact]
        public async Task ValidateParty_AsAuthenticatedUser_NotValidParty_False()
        {
            // Arrange
            string token = PrincipalUtil.GetToken(20000490, 4);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage response = await _client.GetAsync("authorization/api/v1/parties/1337/validate?userid=20000490", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.False(await response.Content.ReadFromJsonAsync<bool>(cancellationToken: TestContext.Current.CancellationToken));
        }

        /// <summary>
        /// Test case: Validate a party in the list of a different user than the authenticated user
        /// Expected: Should return status code 403 Forbidden
        /// </summary>
        [Fact]
        public async Task ValidateParty_NotAsAuthenticatedUser_Returns403ForNonAuthenticatedUser()
        {
            // Arrange
            string token = PrincipalUtil.GetToken(20000490, 4);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage response = await _client.GetAsync("authorization/api/v1/parties/50002598/validate?userid=1337", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        /// <summary>
        /// Test case: Validate a party without specifying user id query param
        /// Expected: Should return status code 404 NotFound
        /// </summary>
        [Fact]
        public async Task ValidateParty_WithoutUserQuery_Returns404ForMissingUserQuery()
        {
            // Arrange
            string token = PrincipalUtil.GetToken(20000490, 4);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Act
            HttpResponseMessage response = await _client.GetAsync("authorization/api/v1/parties/50002598/validate", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        /// <summary>
        /// Test case: Get the party list when Access Management answers 403, as it does for a token without the end user scope.
        /// Expected: Should return 403 Forbidden, not 500.
        /// </summary>
        [Fact]
        public async Task GetPartyList_AccessManagementForbids_Returns403()
        {
            // Arrange
            Mock<IAccessManagementWrapper> accessManagement = new();
            accessManagement
                .Setup(a => a.GetAuthorizedParties(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("forbidden", null, HttpStatusCode.Forbidden));
            HttpClient client = BuildClientWith(accessManagement.Object);

            // Act
            HttpResponseMessage response = await client.GetAsync("authorization/api/v1/parties?userid=20000490", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        /// <summary>
        /// Test case: Validate a party when Access Management answers 403, as it does for a token without the end user scope.
        /// Expected: Should return 403 Forbidden, not 500.
        /// </summary>
        [Fact]
        public async Task ValidateParty_AccessManagementForbids_Returns403()
        {
            // Arrange
            Mock<IAccessManagementWrapper> accessManagement = new();
            accessManagement
                .Setup(a => a.GetAuthorizedParty(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("forbidden", null, HttpStatusCode.Forbidden));
            HttpClient client = BuildClientWith(accessManagement.Object);

            // Act
            HttpResponseMessage response = await client.GetAsync("authorization/api/v1/parties/50002598/validate?userid=20000490", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        private HttpClient BuildClientWith(IAccessManagementWrapper accessManagement)
        {
            HttpClient client = _fixture.WithWebHostBuilder(builder =>
                builder.ConfigureTestServices(services => services.AddSingleton(accessManagement)))
                .CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", PrincipalUtil.GetToken(20000490, 4));
            return client;
        }
    }
}

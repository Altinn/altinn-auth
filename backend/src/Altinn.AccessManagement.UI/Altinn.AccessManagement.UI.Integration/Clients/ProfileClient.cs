using System;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Altinn.AccessManagement.UI.Core.ClientInterfaces;
using Altinn.AccessManagement.UI.Core.Extensions;
using Altinn.AccessManagement.UI.Core.Helpers;
using Altinn.AccessManagement.UI.Core.Models.Profile;
using Altinn.AccessManagement.UI.Core.Services.Interfaces;
using Altinn.AccessManagement.UI.Integration.Configuration;
using Altinn.AccessManagement.UI.Integration.Util;
using Altinn.Authorization.ProblemDetails;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Altinn.AccessManagement.UI.Integration.Clients
{
    /// <summary>
    /// client that integrates with the platform profile api
    /// </summary>
    public class ProfileClient : IProfileClient
    {
        private readonly ILogger _logger;
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly PlatformSettings _platformSettings;
        private readonly IAccessTokenProvider _accessTokenProvider;
        private readonly JsonSerializerOptions _serializerOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        /// <summary>
        /// Initializes a new instance of the <see cref="ProfileClient"/> class
        /// </summary>
        /// <param name="httpClient">the handler for httpclient service</param>
        /// <param name="logger">the handler for logger service</param>
        /// <param name="httpContextAccessor">the handler for httpcontextaccessor service</param>
        /// <param name="platformSettings"> platform settings configuration</param>
        /// <param name="accessTokenProvider">the handler for access token generator</param>
        public ProfileClient(
            HttpClient httpClient,
            ILogger<ProfileClient> logger,
            IHttpContextAccessor httpContextAccessor,
            IOptions<PlatformSettings> platformSettings,
            IAccessTokenProvider accessTokenProvider)
        {
            _logger = logger;
            _platformSettings = platformSettings.Value;
            httpClient.BaseAddress = new Uri(_platformSettings.ApiProfileEndpoint);
            httpClient.DefaultRequestHeaders.Add(_platformSettings.SubscriptionKeyHeaderName, _platformSettings.SubscriptionKey);
            _client = httpClient;
            _httpContextAccessor = httpContextAccessor;
            _accessTokenProvider = accessTokenProvider;
        }

        /// <inheritdoc/>
        public async Task<UserProfile> GetUserProfile(int userId, CancellationToken cancellationToken = default)
        {
            UserProfile userProfile = null;
            try
            {
                string endpointUrl = $"users/{userId}";
                userProfile = await GetUserProfileFromEndpoint(endpointUrl, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ProfileClient // GetUserProfile // Exception");
                throw;
            }

            return userProfile;
        }

        /// <inheritdoc/>
        public async Task<UserProfile> GetUserProfile(Guid uuid, CancellationToken cancellationToken = default)
        {
            UserProfile userProfile = null;
            try
            {
                string endpointUrl = $"users/byuuid/{uuid}";
                userProfile = await GetUserProfileFromEndpoint(endpointUrl, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ProfileClient // GetUserProfile // Exception");
                throw;
            }

            return userProfile;
        }

        /// <inheritdoc/>
        public async Task<ProfileSettingPreference> PatchCurrentUserProfileSetting(ProfileSettingPreference settingsChange, CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"users/current/profilesettings";
                string token = AltinnCore.Authentication.Utils.JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                var accessToken = await _accessTokenProvider.GetAccessToken();

                StringContent requestBody = new StringContent(JsonSerializer.Serialize(settingsChange, _serializerOptions), Encoding.UTF8, "application/json");

                HttpResponseMessage response = await _client.PatchAsync(token, endpointUrl, requestBody, accessToken, cancellationToken);

                var resString = await response.Content.ReadAsStringAsync(cancellationToken);
                ProfileSettingPreference newSetting = await ClientUtils.DeserializeIfSuccessfullStatusCode<ProfileSettingPreference>(response);
                return newSetting;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ProfileClient // PatchCurrentUserProfileSetting // Exception");
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<List<NotificationAddressResponse>> GetOrgNotificationAddresses(string orgNumber, CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"organizations/{orgNumber}/notificationaddresses/mandatory";
                string token = AltinnCore.Authentication.Utils.JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                var accessToken = await _accessTokenProvider.GetAccessToken();

                HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken, accessToken);

                // Profile answers 404 for an organization that has no addresses registered
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return new List<NotificationAddressResponse>();
                }

                var resString = await response.Content.ReadAsStringAsync(cancellationToken);
                OrganizationResponse orgNotifications = await ClientUtils.DeserializeIfSuccessfullStatusCode<OrganizationResponse>(response);
                return orgNotifications?.NotificationAddresses;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ProfileClient // GetOrgNotificationAddresses // Exception");
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<Result<NotificationAddressResponse>> PostNewOrganisationNotificationAddress(string orgNumber, NotificationAddressModel notificationAddress, CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"organizations/{orgNumber}/notificationaddresses/mandatory";
                string token = AltinnCore.Authentication.Utils.JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                var accessToken = await _accessTokenProvider.GetAccessToken();

                StringContent requestBody = new StringContent(JsonSerializer.Serialize(notificationAddress, _serializerOptions), Encoding.UTF8, "application/json");

                HttpResponseMessage response = await _client.PostAsync(token, endpointUrl, requestBody, cancellationToken, accessToken);

                return await GetNotificationAddressResult(response, HttpMethod.Post, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ProfileClient // PostNewOrganisationNotificationAddress // Exception");
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<Result<NotificationAddressResponse>> DeleteOrganisationNotificationAddress(string orgNumber, int notificationAddressId, CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"organizations/{orgNumber}/notificationaddresses/mandatory/{notificationAddressId}";
                string token = AltinnCore.Authentication.Utils.JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                var accessToken = await _accessTokenProvider.GetAccessToken();

                HttpResponseMessage response = await _client.DeleteAsync(token, endpointUrl, cancellationToken, accessToken);

                return await GetNotificationAddressResult(response, HttpMethod.Delete, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ProfileClient // DeleteOrganisationNotificationAddress // Exception");
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<Result<NotificationAddressResponse>> UpdateOrganisationNotificationAddress(string orgNumber, int notificationAddressId, NotificationAddressModel notificationAddress, CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"organizations/{orgNumber}/notificationaddresses/mandatory/{notificationAddressId}";
                string token = AltinnCore.Authentication.Utils.JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                var accessToken = await _accessTokenProvider.GetAccessToken();

                StringContent requestBody = new StringContent(JsonSerializer.Serialize(notificationAddress, _serializerOptions), Encoding.UTF8, "application/json");

                HttpResponseMessage response = await _client.PutAsync(token, endpointUrl, requestBody, accessToken, cancellationToken);

                return await GetNotificationAddressResult(response, HttpMethod.Put, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ProfileClient // UpdateOrganisationNotificationAddress // Exception");
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<ProfileGroup> GetFavoriteProfileGroup(CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"users/current/party-groups/favorites";
                string token = AltinnCore.Authentication.Utils.JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                var accessToken = await _accessTokenProvider.GetAccessToken();

                HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken, accessToken);

                var resString = await response.Content.ReadAsStringAsync(cancellationToken);
                ProfileGroup profileGroups = await ClientUtils.DeserializeIfSuccessfullStatusCode<ProfileGroup>(response);
                return profileGroups;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ProfileClient // GetFavoriteProfileGroup // Exception");
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task AddPartyUuidToFavorites(Guid partyUuid, CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"users/current/party-groups/favorites/{partyUuid}";
                string token = AltinnCore.Authentication.Utils.JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                var accessToken = await _accessTokenProvider.GetAccessToken();

                HttpResponseMessage response = await _client.PutAsync(token, endpointUrl, null, accessToken, cancellationToken);

                var resString = await response.Content.ReadAsStringAsync(cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpStatusException("Unexpected response from Profile", response.ReasonPhrase, response.StatusCode, string.Empty);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ProfileClient // AddPartyUuidToFavorites // Exception");
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task DeletePartyUuidFromFavorites(Guid partyUuid, CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"users/current/party-groups/favorites/{partyUuid}";
                string token = AltinnCore.Authentication.Utils.JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                var accessToken = await _accessTokenProvider.GetAccessToken();

                HttpResponseMessage response = await _client.DeleteAsync(token, endpointUrl, cancellationToken, accessToken);

                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpStatusException("Unexpected response from Profile", response.ReasonPhrase, response.StatusCode, string.Empty);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ProfileClient // DeletePartyUuidFromFavorites // Exception");
                throw;
            }
        }

        private async Task<Result<NotificationAddressResponse>> GetNotificationAddressResult(HttpResponseMessage response, HttpMethod method, CancellationToken cancellationToken)
        {
            string responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return JsonSerializer.Deserialize<NotificationAddressResponse>(responseContent, _serializerOptions);
            }

            _logger.LogError("AccessManagement.UI // ProfileClient // {Method} notification address // Unexpected HttpStatusCode: {StatusCode}", method, response.StatusCode);

            return SettingsProblemMapper.MapToSettingsUiError(responseContent, response.StatusCode, method);
        }

        private async Task<UserProfile> GetUserProfileFromEndpoint(string endpointUrl, CancellationToken cancellationToken)
        {
            string token = AltinnCore.Authentication.Utils.JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var accessToken = await _accessTokenProvider.GetAccessToken();

            HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken, accessToken);

            if (response.StatusCode == System.Net.HttpStatusCode.OK)
            {
                string responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                };
                options.Converters.Add(new JsonStringEnumConverter());
                UserProfile userProfile = JsonSerializer.Deserialize<UserProfile>(responseContent, options);
                return userProfile;
            }
            else
            {
                _logger.LogError($"Getting user profile information from platform failed with statuscode {response.StatusCode}");
                return null;
            }
        }
    }
}

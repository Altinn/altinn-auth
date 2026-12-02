using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Altinn.AccessManagement.UI.Core.ClientInterfaces;
using Altinn.AccessManagement.UI.Core.Extensions;
using Altinn.AccessManagement.UI.Core.Helpers;
using Altinn.AccessManagement.UI.Core.Models.AccessPackage;
using Altinn.AccessManagement.UI.Core.Models.SingleRight;
using Altinn.AccessManagement.UI.Core.Services.Interfaces;
using Altinn.AccessManagement.UI.Integration.Configuration;
using Altinn.AccessManagement.UI.Integration.Util;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Altinn.AccessManagement.UI.Integration.Clients
{
    /// <summary>
    /// Client for interacting with Single Rights API
    /// </summary>
    public class SingleRightClient : ISingleRightClient
    {
        private readonly ILogger _logger;
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly PlatformSettings _platformSettings;
        private readonly JsonSerializerOptions _serializerOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        /// <summary>
        /// Initializes a new instance of the <see cref="SingleRightClient"/> class
        /// </summary>
        /// <param name="httpClient">the handler for httpclient service</param>
        /// <param name="logger">the handler for logger service</param>
        /// <param name="httpContextAccessor">the handler for httpcontextaccessor service</param>
        /// <param name="platformSettings"> platform settings configuration</param>
        public SingleRightClient(
            HttpClient httpClient,
            ILogger<AccessPackageClient> logger,
            IHttpContextAccessor httpContextAccessor,
            IOptions<PlatformSettings> platformSettings)
        {
            _logger = logger;
            _platformSettings = platformSettings.Value;
            httpClient.BaseAddress = new Uri(_platformSettings.ApiAccessManagementEndpoint + "v1/");
            httpClient.DefaultRequestHeaders.Add(_platformSettings.SubscriptionKeyHeaderName, _platformSettings.SubscriptionKey);
            _client = httpClient;
            _httpContextAccessor = httpContextAccessor;
        }

        /// <inheritdoc />
        public async Task<ResourceCheckDto> GetDelegationCheck(Guid from, string resource, CancellationToken cancellationToken = default)
        {
            string endpointUrl = $"enduser/connections/resources/delegationcheck?party={from}&resource={resource}";
            string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

            HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken);

            return await ClientUtils.DeserializeIfSuccessfullStatusCode<ResourceCheckDto>(response);
        }

        /// <inheritdoc />
        public async Task<List<ResourcePermission>> GetDelegatedResources(string languageCode, Guid party, Guid from, Guid? to, CancellationToken cancellationToken = default)
        {
            string endpointUrl = $"enduser/connections/resources?party={party}&from={from}";
            if (to.HasValue)
            {
                endpointUrl += $"&to={to.Value}";
            }

            string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

            HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken, languageCode: languageCode);
            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

            return await ClientUtils.DeserializeIfSuccessfullStatusCode<List<ResourcePermission>>(response, _logger, "SingleRightClient // GetDelegatedResources");
        }

        /// <inheritdoc />
        public async Task<ResourceRight> GetDelegatedResourceRights(string languageCode, Guid party, Guid from, Guid to, string resource, CancellationToken cancellationToken = default)
        {
            string endpointUrl = $"enduser/connections/resources/rights?party={party}&to={to}&from={from}&resource={resource}";
            string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

            HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken, languageCode: languageCode);
            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

            return await ClientUtils.DeserializeIfSuccessfullStatusCode<ResourceRight>(response, _logger, "SingleRightClient // GetDelegatedResourceRights");
        }

        /// <inheritdoc />
        public async Task<HttpResponseMessage> CreateSingleRightsAccess(Guid party, Guid to, Guid from, string resourceId, List<string> actionKeys, CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"enduser/connections/resources/rights?party={party}&to={to}&from={from}&resource={resourceId}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var rightKeys = new { directRightKeys = actionKeys };
                string requestBody = JsonSerializer.Serialize(rightKeys, _serializerOptions);
                StringContent content = new StringContent(requestBody, System.Text.Encoding.UTF8, "application/json");

                var httpResponse = await _client.PostAsync(token, endpointUrl, content, cancellationToken);
                var responseContent = await httpResponse.Content.ReadAsStringAsync(cancellationToken);
                return httpResponse;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // SingleRightClient // CreateSingleRightsAccess // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<HttpResponseMessage> UpdateSingleRightsAccess(Guid party, Guid to, Guid from, string resourceId, List<string> actionKeys, CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"enduser/connections/resources/rights?party={party}&to={to}&from={from}&resource={resourceId}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var rightKeys = new { directRightKeys = actionKeys };
                string requestBody = JsonSerializer.Serialize(rightKeys, _serializerOptions);
                StringContent content = new StringContent(requestBody, System.Text.Encoding.UTF8, "application/json");
                var httpResponse = await _client.PutAsync(token, endpointUrl, content, cancellationToken: cancellationToken);
                return httpResponse;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // SingleRightClient // UpdateSingleRightsAccess // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<HttpResponseMessage> RevokeResourceDelegation(Guid party, Guid from, Guid to, string resourceId, CancellationToken cancellationToken = default)
        {
            string endpointUrl = $"enduser/connections/resources?party={party}&to={to}&from={from}&resource={resourceId}";
            string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

            HttpResponseMessage response = await _client.DeleteAsync(token, endpointUrl, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return response;
            }

            _logger.LogError("Revoke resource delegation from accessmanagement failed with {StatusCode}", response.StatusCode);
            throw new HttpStatusException("StatusError", "Unexpected response status from Access Management", response.StatusCode, Activity.Current?.Id ?? _httpContextAccessor.HttpContext?.TraceIdentifier);
        }
    }
}

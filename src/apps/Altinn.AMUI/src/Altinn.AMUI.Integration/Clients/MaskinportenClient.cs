using System.Text.Json;
using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Extensions;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.ClientDelegation;
using Altinn.AMUI.Core.Models.Maskinporten;
using Altinn.AMUI.Core.Models.SingleRight;
using Altinn.AMUI.Integration.Configuration;
using Altinn.AMUI.Integration.Util;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Altinn.AMUI.Integration.Clients
{
    /// <summary>
    /// Client for interacting with Maskinporten administration endpoints.
    /// </summary>
    public class MaskinportenClient : IMaskinportenClient
    {
        private readonly ILogger _logger;
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly PlatformSettings _platformSettings;
        private readonly JsonSerializerOptions _serializerOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        /// <summary>
        /// Initializes a new instance of the <see cref="MaskinportenClient"/> class.
        /// </summary>
        /// <param name="httpClient">The http client.</param>
        /// <param name="logger">The logger.</param>
        /// <param name="httpContextAccessor">The http context accessor.</param>
        /// <param name="platformSettings">Platform settings configuration.</param>
        public MaskinportenClient(
            HttpClient httpClient,
            ILogger<MaskinportenClient> logger,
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
        public async Task<IEnumerable<MaskinportenConnection>> GetSuppliers(Guid party, string supplier = null, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = string.IsNullOrWhiteSpace(supplier)
                ? $"enduser/maskinportensuppliers?party={party}"
                : $"enduser/maskinportensuppliers?party={party}&supplier={Uri.EscapeDataString(supplier)}";

            HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken);
            return await ClientUtils.DeserializeIfSuccessfullStatusCode<IEnumerable<MaskinportenConnection>>(response, _logger, "MaskinportenClient.GetSuppliers");
        }

        /// <inheritdoc />
        public async Task<ResourceCheckDto> ResourceDelegationCheck(Guid party, string resource, string languageCode, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = $"enduser/maskinportensuppliers/resources/delegationcheck?party={party}&resource={Uri.EscapeDataString(resource)}";

            HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken, languageCode: languageCode);
            return await ClientUtils.DeserializeIfSuccessfullStatusCode<ResourceCheckDto>(response, _logger, "MaskinportenClient.ResourceDelegationCheck");
        }

        /// <inheritdoc />
        public async Task<bool> AddSupplierResource(Guid party, string supplier, string resource, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = $"enduser/maskinportensuppliers/resources?party={party}&supplier={Uri.EscapeDataString(supplier)}&resource={Uri.EscapeDataString(resource)}";

            HttpResponseMessage response = await _client.PostAsync(token, endpointUrl, null, cancellationToken);
            string responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("AccessManagement.UI // MaskinportenClient.AddSupplierResource // Unexpected HttpStatusCode: {StatusCode}\n {responseBody}", response.StatusCode, responseContent);
                throw new HttpStatusException("StatusError", "Unexpected response status from Access Management", response.StatusCode, _httpContextAccessor.HttpContext?.TraceIdentifier, responseContent);
            }

            return JsonSerializer.Deserialize<bool>(responseContent, _serializerOptions);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<ResourcePermission>> GetSupplierResources(Guid party, string languageCode, string supplier = null, string resource = null, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = $"enduser/maskinportensuppliers/resources?party={party}";

            if (!string.IsNullOrWhiteSpace(supplier))
            {
                endpointUrl += $"&supplier={Uri.EscapeDataString(supplier)}";
            }

            if (!string.IsNullOrWhiteSpace(resource))
            {
                endpointUrl += $"&resource={Uri.EscapeDataString(resource)}";
            }

            HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken, languageCode: languageCode);
            return await ClientUtils.DeserializeIfSuccessfullStatusCode<IEnumerable<ResourcePermission>>(response, _logger, "MaskinportenClient.GetSupplierResources");
        }

        /// <inheritdoc />
        public async Task RemoveSupplierResource(Guid party, string supplier, string resource, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = $"enduser/maskinportensuppliers/resources?party={party}&supplier={Uri.EscapeDataString(supplier)}&resource={Uri.EscapeDataString(resource)}";

            HttpResponseMessage response = await _client.DeleteAsync(token, endpointUrl, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            string responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("AccessManagement.UI // MaskinportenClient.RemoveSupplierResource // Unexpected HttpStatusCode: {StatusCode}\n {responseBody}", response.StatusCode, responseContent);
            throw new HttpStatusException("StatusError", "Unexpected response status from Access Management", response.StatusCode, _httpContextAccessor.HttpContext?.TraceIdentifier, responseContent);
        }

        /// <inheritdoc />
        public async Task<AssignmentDto> AddSupplier(Guid party, string supplier, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = $"enduser/maskinportensuppliers?party={party}&supplier={supplier}";

            HttpResponseMessage response = await _client.PostAsync(token, endpointUrl, null, cancellationToken);
            string responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("AccessManagement.UI // MaskinportenClient.AddSupplier // Unexpected HttpStatusCode: {StatusCode}\n {responseBody}", response.StatusCode, responseContent);
                throw new HttpStatusException("StatusError", "Unexpected response status from Access Management", response.StatusCode, _httpContextAccessor.HttpContext?.TraceIdentifier, responseContent);
            }

            return JsonSerializer.Deserialize<AssignmentDto>(responseContent, _serializerOptions);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<MaskinportenConnection>> GetConsumers(Guid party, string consumer = null, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = string.IsNullOrWhiteSpace(consumer)
                ? $"enduser/maskinportenconsumers?party={party}"
                : $"enduser/maskinportenconsumers?party={party}&consumer={Uri.EscapeDataString(consumer)}";

            HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken);
            return await ClientUtils.DeserializeIfSuccessfullStatusCode<IEnumerable<MaskinportenConnection>>(response, _logger, "MaskinportenClient.GetConsumers");
        }

        /// <inheritdoc />
        public async Task RemoveSupplier(Guid party, string supplier, bool cascade = false, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = $"enduser/maskinportensuppliers?party={party}&supplier={supplier}&cascade={cascade}";

            HttpResponseMessage response = await _client.DeleteAsync(token, endpointUrl, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            string responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("AccessManagement.UI // MaskinportenClient.RemoveSupplier // Unexpected HttpStatusCode: {StatusCode}\n {responseBody}", response.StatusCode, responseContent);
            throw new HttpStatusException("StatusError", "Unexpected response status from Access Management", response.StatusCode, _httpContextAccessor.HttpContext?.TraceIdentifier, responseContent);
        }

        /// <inheritdoc />
        public async Task RemoveConsumer(Guid party, string consumer, bool cascade = false, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = $"enduser/maskinportenconsumers?party={party}&consumer={consumer}&cascade={cascade}";

            HttpResponseMessage response = await _client.DeleteAsync(token, endpointUrl, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            string responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("AccessManagement.UI // MaskinportenClient.RemoveConsumer // Unexpected HttpStatusCode: {StatusCode}\n {responseBody}", response.StatusCode, responseContent);
            throw new HttpStatusException("StatusError", "Unexpected response status from Access Management", response.StatusCode, _httpContextAccessor.HttpContext?.TraceIdentifier, responseContent);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<ResourcePermission>> GetConsumerResources(Guid party, string languageCode, string consumer = null, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = $"enduser/maskinportenconsumers/resources?party={party}";

            if (!string.IsNullOrWhiteSpace(consumer))
            {
                endpointUrl += $"&consumer={Uri.EscapeDataString(consumer)}";
            }

            HttpResponseMessage response = await _client.GetAsync(token, endpointUrl, cancellationToken, languageCode: languageCode);
            return await ClientUtils.DeserializeIfSuccessfullStatusCode<IEnumerable<ResourcePermission>>(response, _logger, "MaskinportenClient.GetConsumerResources");
        }

        /// <inheritdoc />
        public async Task RemoveConsumerResource(Guid party, string consumer, string resource, CancellationToken cancellationToken = default)
        {
            var token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
            var endpointUrl = $"enduser/maskinportenconsumers/resources?party={party}&consumer={Uri.EscapeDataString(consumer)}&resource={Uri.EscapeDataString(resource)}";

            HttpResponseMessage response = await _client.DeleteAsync(token, endpointUrl, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            string responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("AccessManagement.UI // MaskinportenClient.RemoveConsumerResource // Unexpected HttpStatusCode: {StatusCode}\n {responseBody}", response.StatusCode, responseContent);
            throw new HttpStatusException("StatusError", "Unexpected response status from Access Management", response.StatusCode, _httpContextAccessor.HttpContext?.TraceIdentifier, responseContent);
        }
    }
}

using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Altinn.AccessManagement.UI.Core.ClientInterfaces;
using Altinn.AccessManagement.UI.Core.Configuration;
using Altinn.AccessManagement.UI.Core.Extensions;
using Altinn.AccessManagement.UI.Core.Helpers;
using Altinn.AccessManagement.UI.Core.Models.ResourceRegistry;
using Altinn.AccessManagement.UI.Core.Models.ResourceRegistry.ResourceOwner;
using Altinn.AccessManagement.UI.Core.Models.SingleRight;
using Altinn.AccessManagement.UI.Integration.Configuration;
using Altinn.AccessManagement.UI.Integration.Util;
using Altinn.Authorization.ProblemDetails;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Altinn.AccessManagement.UI.Integration.Clients
{
    /// <summary>
    ///     Client implementation for integration with the Resource Registry
    /// </summary>
    [ExcludeFromCodeCoverage]
    public class ResourceRegistryClient : IResourceRegistryClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<IResourceRegistryClient> _logger;

        private readonly CacheConfig _cacheConfig;
        private readonly IMemoryCache _memoryCache;

        /// <summary>
        ///     Initializes a new instance of the <see cref="ResourceRegistryClient" /> classß
        /// </summary>
        /// <param name="settings">The resource registry config settings</param>
        /// <param name="httpClient">Http client</param>
        /// <param name="logger">Logger instance for this ResourceRegistryClient</param>
        /// <param name="memoryCache">the handler for cache</param>
        /// <param name="cacheConfig">the handler for cache configuration</param>
        public ResourceRegistryClient(
            IOptions<PlatformSettings> settings,
            HttpClient httpClient,
            ILogger<IResourceRegistryClient> logger,
            IMemoryCache memoryCache,
            IOptions<CacheConfig> cacheConfig)
        {
            PlatformSettings platformSettings = settings.Value;
            _httpClient = httpClient;
            _httpClient.BaseAddress = new Uri(platformSettings.ApiResourceRegistryEndpoint);
            _httpClient.Timeout = new TimeSpan(0, 0, 30);
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            _logger = logger;
            _memoryCache = memoryCache;
            _cacheConfig = cacheConfig.Value;
        }

        /// <inheritdoc />
        public async Task<ServiceResource> GetResource(string resourceId, string versionId = null, CancellationToken cancellationToken = default)
        {
            try
            {
                ServiceResource result = null;
                string endpointUrl = $"v1/resource/{Uri.EscapeDataString(resourceId ?? string.Empty)}";

                if (!string.IsNullOrEmpty(versionId))
                {
                    endpointUrl += $"?versionId={Uri.EscapeDataString(versionId)}";
                }

                HttpResponseMessage response = await _httpClient.GetAsync(endpointUrl, cancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    JsonSerializerOptions options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true,
                    };
                    string content = await response.Content.ReadAsStringAsync(cancellationToken);
                    result = JsonSerializer.Deserialize<ServiceResource>(content, options);
                }

                return await Task.FromResult(result);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ResourceClient // GetResource // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<List<ServiceResource>> GetResources(CancellationToken cancellationToken = default)
        {
            List<ServiceResource> resources = null;

            try
            {
                // It's not possible to filter on AltinnApp or Altinn2Service for this endpoint
                string endpointUrl = "v1/resource/search";

                HttpResponseMessage response = await _httpClient.GetAsync(endpointUrl, cancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    JsonSerializerOptions options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true,
                    };
                    string content = await response.Content.ReadAsStringAsync(cancellationToken);
                    resources = JsonSerializer.Deserialize<List<ServiceResource>>(content, options);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AccessManagement.UI // ResourceClient // SearchResources // Exception");
                throw;
            }

            return resources;
        }

        /// <inheritdoc />
        public async Task<OrgList> GetAllResourceOwners(CancellationToken cancellationToken = default)
        {
            string endpointUrl = "v1/resource/orgs";
            string cacheKey = "all_resource_owners";
            if (!_memoryCache.TryGetValue(cacheKey, out OrgList resourceOwners))
            {
                try
                {
                    HttpResponseMessage response = await _httpClient.GetAsync(endpointUrl, cancellationToken);

                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        JsonSerializerOptions options = new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true,
                        };
                        string content = await response.Content.ReadAsStringAsync(cancellationToken);
                        resourceOwners = JsonSerializer.Deserialize<OrgList>(content, options);
                        MemoryCacheEntryOptions cacheEntryOptions = new MemoryCacheEntryOptions()
                            .SetPriority(CacheItemPriority.High)
                            .SetAbsoluteExpiration(new TimeSpan(0, _cacheConfig.ResourceOwnerCacheTimeout, 0));

                        _memoryCache.Set(cacheKey, resourceOwners, cacheEntryOptions);
                        return resourceOwners;
                    }
                    else
                    {
                        _logger.LogError("Getting service owners from resourceregistry/api/v1/resource/orgs failed with {StatusCode}", response.StatusCode);
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    _logger.LogError(e, "AccessManagement.UI // ResourceClient // SearchResources // Exception");
                    throw;
                }
            }

            return resourceOwners;
        }

        /// <inheritdoc />
        public async Task<List<ServiceResource>> GetResourceList(bool includeMigratedApps = false, CancellationToken cancellationToken = default)
        {
            JsonSerializerOptions options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
            };
            try
            {
                string endpointUrl = "v1/resource/resourcelist";

                if (includeMigratedApps)
                {
                    endpointUrl += "?includeMigratedApps=true";
                }

                HttpResponseMessage response = await _httpClient.GetAsync(endpointUrl, cancellationToken);
                string content = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.StatusCode == HttpStatusCode.OK)
                {
                    return JsonSerializer.Deserialize<List<ServiceResource>>(content, options);
                }

                HttpStatusException error = JsonSerializer.Deserialize<HttpStatusException>(content, options);
                throw error;
            }
            catch (Exception ex) when (ex is not HttpStatusException && (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested))
            {
                _logger.LogError(ex, "AccessManagement.UI // ResourceRegistryClient // ResourceList // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<List<Right>> GetResourceRights(string resourceId, string languageCode = "nb", CancellationToken cancellationToken = default)
        {
            string endpointUrl = $"v2/resource/{Uri.EscapeDataString(resourceId ?? string.Empty)}/policy/rights";

            HttpResponseMessage response = await _httpClient.GetAsync(null, endpointUrl, cancellationToken, languageCode: languageCode);
            return await ClientUtils.DeserializeIfSuccessfullStatusCode<List<Right>>(response);
        }
    }
}

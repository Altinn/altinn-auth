#nullable enable

using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Altinn.AccessManagement.Core.Clients.Interfaces;
using Altinn.AccessManagement.Core.Helpers.Extensions;
using Altinn.AccessManagement.Core.Models;
using Altinn.AccessManagement.Core.Models.Consent;
using Altinn.AccessManagement.Core.Models.ResourceRegistry;
using Altinn.AccessManagement.Integration.Configuration;
using Altinn.AccessMgmt.Core.Constants.Translation;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Altinn.AccessManagement.Integration.Clients
{
    /// <summary>
    /// Client implementation for integration with the Resource Registry
    /// </summary>
    [ExcludeFromCodeCoverage]
    public class ResourceRegistryClient : IResourceRegistryClient
    {
        private static readonly HybridCacheEntryOptions ConsentTemplateCacheOptions = new() { Expiration = TimeSpan.FromHours(4) };
        private static readonly string[] ConsentTemplateTag = ["consent"];
        private readonly HttpClient _httpClient = new();
        private readonly ILogger<IResourceRegistryClient> _logger;
        private readonly JsonSerializerOptions options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        private readonly JsonSerializerOptions _serializerOptions = new JsonSerializerOptions() { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase, WriteIndented = true };
        private readonly HybridCache _cache;

        /// <summary>
        /// Initializes a new instance of the <see cref="ResourceRegistryClient"/> class
        /// </summary>
        /// <param name="settings">The resource registry config settings</param>
        /// <param name="logger">Logger instance for this ResourceRegistryClient</param>
        /// <param name="cache">The cache</param>
        public ResourceRegistryClient(IOptions<PlatformSettings> settings, ILogger<IResourceRegistryClient> logger, HybridCache cache)
        {
            PlatformSettings platformSettings = settings.Value;
            ArgumentNullException.ThrowIfNull(platformSettings.ApiResourceRegistryEndpoint);
            _httpClient.BaseAddress = new Uri(platformSettings.ApiResourceRegistryEndpoint);
            _httpClient.Timeout = new TimeSpan(0, 0, 30);
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            _cache = cache;
            _logger = logger;
        }

        /// <inheritdoc/>
        public async Task<ServiceResource?> GetResource(string resourceId, CancellationToken cancellationToken = default)
        {
            string endpointUrl = $"v1/resource/{Uri.EscapeDataString(resourceId)}";

            HttpResponseMessage response = await _httpClient.GetAsync(endpointUrl, cancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                string content = await response.Content.ReadAsStringAsync(cancellationToken);
                return JsonSerializer.Deserialize<ServiceResource>(content, options);
            }

            throw new HttpRequestException($"Failed to get resource from Resource Registry. Status code: {response.StatusCode}");
        }

        /// <inheritdoc/>
        public async Task<List<ServiceResource>?> GetResources(CancellationToken cancellationToken = default, string? searchParams = null)
        {
            string endpointUrl = "v1/resource/search";

            if (!string.IsNullOrWhiteSpace(searchParams))
            {
                string prefix = searchParams.StartsWith("?") ? string.Empty : "?";
                endpointUrl += prefix + searchParams;
            }

            HttpResponseMessage response = await _httpClient.GetAsync(endpointUrl, cancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                string content = await response.Content.ReadAsStringAsync(cancellationToken);
                return JsonSerializer.Deserialize<List<ServiceResource>>(content, options);
            }

            throw new HttpRequestException($"Failed to get resources from Resource Registry. Status code: {response.StatusCode}");
        }

        /// <inheritdoc/>
        public async Task<List<ServiceResource>?> GetResourceList(CancellationToken cancellationToken = default)
        {
            string endpointUrl = $"v1/resource/resourcelist";

            HttpResponseMessage response = await _httpClient.GetAsync(endpointUrl, cancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                string content = await response.Content.ReadAsStringAsync(cancellationToken);
                return JsonSerializer.Deserialize<List<ServiceResource>>(content, options);
            }

            throw new HttpRequestException($"Failed to get resource list from Resource Registry. Status code: {response.StatusCode}");
        }

        /// <inheritdoc/>
        public async Task<IDictionary<string, IEnumerable<BaseAttribute>>> GetSubjectResources(IEnumerable<string> subjects, CancellationToken cancellationToken = default)
        {
            string endpointUrl = $"v1/resource/bysubjects";
            Dictionary<string, IEnumerable<BaseAttribute>> subjectResources = new Dictionary<string, IEnumerable<BaseAttribute>>();
            StringContent requestBody = new StringContent(JsonSerializer.Serialize(subjects), Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _httpClient.PostAsync(endpointUrl, requestBody, cancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                string content = await response.Content.ReadAsStringAsync(cancellationToken);
                PaginatedResult<SubjectResources>? result = JsonSerializer.Deserialize<PaginatedResult<SubjectResources>>(content, options);

                if (result != null && result.Items != null)
                {
                    foreach (SubjectResources resultItem in result.Items)
                    {
                        subjectResources.Add(resultItem.Subject.Urn, resultItem.Resources);
                    }
                }
            }

            return subjectResources;
        }

        /// <inheritdoc/>
        public async Task<ConsentTemplate> GetConsentTemplate(string templateId, int? version, CancellationToken cancellationToken = default)
        {
            List<ConsentTemplate>? templates = await GetConsentTemplates();
            ConsentTemplate? consentTemplate = templates?.FirstOrDefault(t => t.Id.Equals(templateId, StringComparison.OrdinalIgnoreCase));
            if (consentTemplate == null)
            {
                throw new KeyNotFoundException($"Consent template with id {templateId} and version {version} not found.");
            }

            return consentTemplate;
        }

        /// <inheritdoc/>
        public async Task<List<RightDto>?> GetPolicyRightsV2(string resource, string languageCode = "nb", CancellationToken cancellationToken = default)
        {
            try
            {
                string endpointUrl = $"v2/resource/{Uri.EscapeDataString(resource)}/policy/rights";
                HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, endpointUrl);
                request.Headers.Add(TranslationConstants.AcceptLanguageHeader, languageCode);

                HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    string content = await response.Content.ReadAsStringAsync(cancellationToken);
                    return JsonSerializer.Deserialize<List<RightDto>>(content, options);
                }

                _logger.LogError("AccessManagement // ResourceRegistryClient // GetPolicyRights // NonOkHttpResult");
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement // ResourceRegistryClient // GetPolicyRights // Exception");
                throw;
            }
        }

        private async Task<List<ConsentTemplate>?> GetConsentTemplates()
        {
            // Temp location. Will be moved to CDN
            string url = "https://raw.githubusercontent.com/Altinn/altinn-studio-docs/master/content/authorization/architecture/resourceregistry/consent_templates.json";

            // Four hours absolute (was four hours sliding, which HybridCache has no equivalent for): a busy pod refetches
            // once per window instead of never.
            return await _cache.GetOrFetchAsync(
                "resource:consent-templates",
                async ct =>
                {
                    try
                    {
                        HttpResponseMessage response = await _httpClient.GetAsync(url, ct);
                        response.EnsureSuccessStatusCode();
                        string consentTemplatesString = await response.Content.ReadAsStringAsync(ct);
                        return JsonSerializer.Deserialize<List<ConsentTemplate>>(consentTemplatesString, _serializerOptions);
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException("Something went wrong when retrieving consent templates", ex);
                    }
                },
                ConsentTemplateCacheOptions,
                ConsentTemplateTag,
                CancellationToken.None);
        }
    }
}

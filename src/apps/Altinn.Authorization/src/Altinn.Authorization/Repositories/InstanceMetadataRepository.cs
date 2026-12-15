using System.Diagnostics.CodeAnalysis;
using System.Net;
using Altinn.Common.AccessTokenClient.Services;
using Altinn.Platform.Authorization.Configuration;
using Altinn.Platform.Authorization.Exceptions;
using Altinn.Platform.Authorization.Extensions;
using Altinn.Platform.Authorization.Helpers;
using Altinn.Platform.Authorization.Repositories.Interface;
using Altinn.Platform.Storage.Interface.Models;
using Microsoft.Extensions.Options;

namespace Altinn.Platform.Authorization.Repositories
{
    /// <summary>
    /// Repository for retrieving instance authentication information from the
    /// Storage HTTP API.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public class InstanceMetadataRepository : IInstanceMetadataRepository
    {
        private readonly ILogger<InstanceMetadataRepository> logger;
        private readonly HttpClient _storageClient;
        private readonly IAccessTokenGenerator _accessTokenGenerator;

        /// <summary>
        /// Initializes a new instance of the <see cref="InstanceMetadataRepository"/> class.
        /// </summary>
        /// <param name="logger">the logger</param>
        /// <param name="storageClient">Storage client</param>
        /// <param name="platformSettings">Storage config</param>
        /// <param name="accessTokenGenerator">Generates the platform access token that Storage requires on the auth info endpoint</param>
        public InstanceMetadataRepository(ILogger<InstanceMetadataRepository> logger, HttpClient storageClient, IOptions<PlatformSettings> platformSettings, IAccessTokenGenerator accessTokenGenerator)
        {
            this.logger = logger;
            _storageClient = storageClient;
            _accessTokenGenerator = accessTokenGenerator;
            storageClient.BaseAddress = new Uri(platformSettings.Value.ApiStorageEndpoint);
        }

        /// <inheritdoc/>
        public async Task<AuthInfo> GetAuthInfo(string instanceId)
        {
            string accessToken;
            try
            {
                accessToken = _accessTokenGenerator.GenerateAccessToken("platform", "authorization");
            }
            catch (Exception ex)
            {
                // The development generator fetches the token over HTTP and throws when that fails.
                throw new DependencyFailedException(DependencyCall.Storage, null, ex);
            }

            if (string.IsNullOrEmpty(accessToken))
            {
                // The production generator logs and returns null when it cannot sign. Fail this lookup without calling Storage.
                throw new DependencyFailedException(DependencyCall.Storage, null);
            }

            HttpResponseMessage response = await DependencyCall.SendAsync(DependencyCall.Storage, () => _storageClient.GetAsync($"instances/{instanceId}/process/authinfo", platformAccessToken: accessToken));
            if (response.StatusCode == HttpStatusCode.OK)
            {
                string responseData = await response.Content.ReadAsStringAsync();
                return Newtonsoft.Json.JsonConvert.DeserializeObject<AuthInfo>(responseData);
            }
            else
            {
                string reason = await response.Content.ReadAsStringAsync();
                logger.LogError("// InstanceMetadataRepository // GetAuthInfo // Failed to lookup auth info from storage. Response {Response}. \n Reason {Reason}.", response, reason);

                throw await PlatformHttpException.CreateAsync(response);
            }
        }
    }
}

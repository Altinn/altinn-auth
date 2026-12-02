using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Altinn.AccessManagement.UI.Core.ClientInterfaces;
using Altinn.AccessManagement.UI.Core.Enums;
using Altinn.AccessManagement.UI.Core.Helpers;
using Altinn.AccessManagement.UI.Core.Models;
using Altinn.AccessManagement.UI.Core.Models.AccessPackage;
using Altinn.AccessManagement.UI.Core.Models.Common;
using Altinn.AccessManagement.UI.Core.Models.Role;
using Altinn.AccessManagement.UI.Core.Models.SingleRight;
using Altinn.AccessManagement.UI.Mocks.Utils;
using Altinn.Authorization.ProblemDetails;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;


namespace Altinn.AccessManagement.UI.Mocks.Mocks
{
    /// <summary>
    ///     Mock class for <see cref="IAccessPackageClient"></see> interface
    /// </summary>
    public class SingleRightClientMock : ISingleRightClient
    {
        private static readonly JsonSerializerOptions options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };
        private readonly string dataFolder;

        /// <summary>
        ///     Initializes a new instance of the <see cref="SingleRightClientMock" /> class
        /// </summary>
        public SingleRightClientMock(
            HttpClient httpClient,
            ILogger<SingleRightClientMock> logger,
            IHttpContextAccessor httpContextAccessor)
        {
            dataFolder = Path.Combine(Path.GetDirectoryName(new Uri(typeof(SingleRightClientMock).Assembly.Location).LocalPath), "Data");
        }


        /// <inheritdoc />
        public Task<ResourceCheckDto> GetDelegationCheck(Guid from, string resource, CancellationToken cancellationToken = default)
        {
            ThrowExceptionIfTriggerParty(from.ToString());

            try
            {
                string dataPath = Path.Combine(dataFolder, "SingleRight", "DelegationCheck", $"{resource}.json");
                return Task.FromResult(Util.GetMockData<ResourceCheckDto>(dataPath));
            }
            catch
            {
                throw new HttpStatusException("StatusError", "Unexpected mockResponse status from Access Management", HttpStatusCode.BadRequest, "");
            }
        }

        /// <inheritdoc />
        public Task<List<ResourcePermission>> GetDelegatedResources(string languageCode, Guid party, Guid from, Guid? to, CancellationToken cancellationToken = default)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(from.ToString());

            string dataPath = Path.Combine(dataFolder, "SingleRight", "GetDelegations", "delegations.json");
            return Task.FromResult(Util.GetMockData<List<ResourcePermission>>(dataPath));
        }

        /// <inheritdoc />
        public Task<ResourceRight> GetDelegatedResourceRights(string languageCode, Guid party, Guid from, Guid to, string resource, CancellationToken cancellationToken = default)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(from.ToString());

            try
            {
                string dataPath = Path.Combine(dataFolder, "SingleRight", "GetResourceRights", $"{resource}.json");
                return Task.FromResult(Util.GetMockData<ResourceRight>(dataPath));
            }
            catch (FileNotFoundException)
            {
                throw new HttpStatusException("NotFound", $"Resource '{resource}' not found", HttpStatusCode.NotFound, "");
            }
        }

        /// <inheritdoc />
        public Task<HttpResponseMessage> CreateSingleRightsAccess(Guid party, Guid to, Guid from, string resourceId, List<string> actionKeys, CancellationToken cancellationToken = default)
        {
            ThrowExceptionIfTriggerParty(from.ToString());

            if (!HasMockData("CreateDelegation", resourceId))
            {
                throw new HttpStatusException("StatusError", "Unexpected mockResponse status from Access Management", HttpStatusCode.BadRequest, "");
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }

        /// <inheritdoc />
        public Task<HttpResponseMessage> UpdateSingleRightsAccess(Guid party, Guid to, Guid from, string resourceId, List<string> actionKeys, CancellationToken cancellationToken = default)
        {
            ThrowExceptionIfTriggerParty(from.ToString());

            if (!HasMockData("CreateDelegation", resourceId))
            {
                throw new HttpStatusException("StatusError", "Unexpected mockResponse status from Access Management", HttpStatusCode.BadRequest, "");
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }

        /// <inheritdoc />
        public async Task<HttpResponseMessage> RevokeResourceDelegation(Guid party, Guid from, Guid to, string resourceId, CancellationToken cancellationToken = default)
        {
            ThrowExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "SingleRight", "RevokeDelegation");

            var mockResponse = await Util.GetMockedHttpResponse(dataPath, resourceId);
            if (mockResponse.IsSuccessStatusCode)
            {
                return mockResponse;
            }
            throw new HttpStatusException("StatusError", "Unexpected mockResponse status from Access Management", mockResponse.StatusCode, "");
        }

        // A helper for testing handling of exceptions in client
        /// <summary>
        /// Checks whether mock data exists for the resource. The file is looked up by name among the files in the
        /// folder, so the resource id from the request never becomes part of a file path.
        /// </summary>
        private bool HasMockData(string folder, string resourceId)
        {
            string path = Path.Combine(dataFolder, "SingleRight", folder);
            return Directory.EnumerateFiles(path, "*.json").Any(file => Path.GetFileNameWithoutExtension(file) == resourceId);
        }

        private static void ThrowExceptionIfTriggerParty(string id)
        {
            if (id == "********" || id == "00000000-0000-0000-0000-000000000000")
            {
                throw new Exception();
            }
        }

        // A helper for testing handling of HttpStatusException in client
        private static void ThrowHttpStatusExceptionIfTriggerParty(string id)
        {
            if (id == "11111111-1111-1111-1111-111111111111")
            {
                throw new HttpStatusException("StatusError", "Simulated backend error", HttpStatusCode.BadRequest, "");
            }

            if (id == "00000000-0000-0000-0000-000000000404")
            {
                throw new HttpStatusException("Status Error", "Downstream message", HttpStatusCode.NotFound, null, "Downstream message");
            }
        }
    }
}

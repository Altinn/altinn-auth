using Altinn.AccessManagement.UI.Core.Enums;
using Altinn.AccessManagement.UI.Core.Models.ResourceRegistry;
using Altinn.AccessManagement.UI.Core.Models.ResourceRegistry.ResourceOwner;
using Altinn.AccessManagement.UI.Core.Models.SingleRight;

namespace Altinn.AccessManagement.UI.Core.ClientInterfaces
{
    /// <summary>
    ///     Interface for client integration with the Resource Registry
    /// </summary>
    public interface IResourceRegistryClient
    {
        /// <summary>
        ///     Integration point for retrieving a single resoure by it's resource id
        /// </summary>
        /// <param name="resourceId">The identifier of the resource in the Resource Registry</param>
        /// <param name="versionId">The version of the resource in the Resource Registry</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The resource if exists</returns>
        Task<ServiceResource> GetResource(string resourceId, string versionId = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// Integration point for retrieving a list of resources. Weird enough it's not possible to filter on AltinnApp or Altinn2Service for this endpoint.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The resource list if exists</returns>
        Task<List<ServiceResource>> GetResources(CancellationToken cancellationToken = default);

        /// <summary>
        ///     Integration point for retrieving the full list of resources
        /// </summary>
        /// <param name="includeMigratedApps">Indicates whether to include migrated applications in the list</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The resource full list of all resources if exists</returns>
        Task<List<ServiceResource>> GetResourceList(bool includeMigratedApps = false, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Gets list of all resource owners.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of resource owners in string format.</returns>
        Task<OrgList> GetAllResourceOwners(CancellationToken cancellationToken = default);

        /// <summary>
        ///     Gets list of rights for a specified resource, with names on the given language.
        /// </summary>
        /// <param name="resourceId">The id of the resource to get rights for</param>
        /// <param name="languageCode">The language to use for the texts</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of rights.</returns>
        Task<List<Right>> GetResourceRights(string resourceId, string languageCode = "nb", CancellationToken cancellationToken = default);
    }
}

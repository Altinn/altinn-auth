using Altinn.AccessManagement.UI.Core.Enums;
using Altinn.AccessManagement.UI.Core.Models.ResourceRegistry;
using Altinn.AccessManagement.UI.Core.Models.ResourceRegistry.Frontend;

namespace Altinn.AccessManagement.UI.Core.Services.Interfaces
{
    /// <summary>
    ///     Service for resources existing in the ResourceRegister.
    /// </summary>
    public interface IResourceService
    {
        /// <summary>
        ///     Fetches the singleRights resources, processes them with filters and search string if given and then paginates the
        ///     result.
        /// </summary>
        /// <param name="languageCode">The language code.</param>
        /// <param name="searchParams">The parameters that define the search criteria.</param>
        /// <param name="resourceTypes">Optional resource types to include in the search.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The resources that match the filters and search string corresponding to the provided page.</returns>
        Task<PaginatedList<ServiceResourceFE>> GetPaginatedSearchResults(string languageCode, PaginatedSearchParams searchParams, ResourceType[] resourceTypes = null, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Gets a list of Resources from ResourceRegister.
        /// </summary>
        /// <param name="resourceType">The type of resource to be filtered.</param>
        /// <param name="languageCode">logged in user's preferred language.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>resource list based on resource type.</returns>
        Task<List<ServiceResourceFE>> GetResources(ResourceType resourceType, string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Gets a list of Resources from ResourceRegister.
        /// </summary>
        /// <param name="scopes">The scope of the resource.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>resource list based on given scope.</returns>
        Task<List<ServiceResource>> GetResources(string scopes, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Gets a list of Resources from ResourceRegister.
        /// </summary>
        /// <param name="resourceIds">The list of resource ids.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>resource list based on given resource ids.</returns>
        Task<List<ServiceResource>> GetResources(List<string> resourceIds, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Integration point for retrieving a single resoure by it's resource id.
        /// </summary>
        /// <param name="resourceRegistryId">The identifier of the resource in the Resource Registry.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The resource if exists.</returns>
        Task<ServiceResource> GetResource(string resourceRegistryId, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Integration point for retrieving a single resource by it's resource id, mapped for frontend use.
        /// </summary>
        /// <param name="resourceRegistryId">The identifier of the resource in the Resource Registry.</param>
        /// <param name="languageCode">The language code.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The resource if it exists.</returns>
        Task<ServiceResourceFE> GetResource(string resourceRegistryId, string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Looks up resources in the resource registry and maps them for frontend use, with the resource owner's
        ///     logo resolved. Resources that cannot be found or fail to load are left out.
        /// </summary>
        /// <param name="resourceIds">Resource registry ids. Duplicates are looked up once.</param>
        /// <param name="languageCode">The language code.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The found resources, keyed by resource registry id.</returns>
        Task<Dictionary<string, ServiceResourceFE>> GetResourcesFE(IEnumerable<string> resourceIds, string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Gets list of all resource owners.
        /// </summary>
        /// <param name="languageCode">The language to use for the texts</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Simplified list of resource owners for frontend.</returns>
        Task<List<ResourceOwnerFE>> GetAllResourceOwners(string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Gets list of resource owners for given resource type.
        /// </summary>
        /// <param name="relevantResourceTypeList">The resource types to find resource owners for</param>
        /// <param name="languageCode">The language to use for the texts</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Simplified list of resource owners for frontend.</returns>
        Task<List<ResourceOwnerFE>> GetResourceOwners(List<ResourceType> relevantResourceTypeList, string languageCode, CancellationToken cancellationToken = default);
    }
}

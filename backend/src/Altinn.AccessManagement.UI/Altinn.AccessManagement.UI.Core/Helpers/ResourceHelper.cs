using Altinn.AccessManagement.UI.Core.ClientInterfaces;
using Altinn.AccessManagement.UI.Core.Models;
using Altinn.AccessManagement.UI.Core.Models.AccessPackage;
using Altinn.AccessManagement.UI.Core.Models.AccessPackage.Frontend;
using Altinn.AccessManagement.UI.Core.Models.Common;
using Altinn.AccessManagement.UI.Core.Models.ResourceRegistry.Frontend;
using Altinn.AccessManagement.UI.Core.Models.SystemUser;
using Altinn.AccessManagement.UI.Core.Models.SystemUser.Frontend;
using Altinn.AccessManagement.UI.Core.Services.Interfaces;

namespace Altinn.AccessManagement.UI.Core.Helpers
{
    /// <summary>
    /// Helper class for mapping resource ids to <see cref="ServiceResourceFE"/>
    /// </summary>
    public class ResourceHelper
    {
        private readonly IResourceService _resourceService;

        private readonly IAccessPackageClient _accessPackageClient;

        private readonly IAltinnCdnService _altinnCdnService;

        /// <summary>
        /// Initializes a new instance of the <see cref="ResourceHelper"/> class.
        /// </summary>
        /// <param name="resourceService">Resource service</param>
        /// <param name="accessPackageClient">Access package API client</param>
        /// <param name="altinnCdnService">Altinn CDN service, used to look up resource owner logos</param>
        public ResourceHelper(IResourceService resourceService, IAccessPackageClient accessPackageClient, IAltinnCdnService altinnCdnService)
        {
            _resourceService = resourceService;
            _accessPackageClient = accessPackageClient;
            _altinnCdnService = altinnCdnService;
        }

        /// <summary>
        /// Maps a list of resource ids to list of <see cref="ServiceResourceFE"/>. Resources that cannot be found are left out.
        /// </summary>
        /// <param name="resourceIds">List of resource ids to map</param>
        /// <param name="languageCode">Language code</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public async Task<List<ServiceResourceFE>> EnrichResources(IEnumerable<string> resourceIds, string languageCode, CancellationToken cancellationToken = default)
        {
            List<string> ids = resourceIds?.ToList() ?? [];
            Dictionary<string, ServiceResourceFE> resources = await _resourceService.GetResourcesFE(ids, languageCode, cancellationToken);
            return ids.Where(resources.ContainsKey).Select(id => resources[id]).ToList();
        }

        /// <summary>
        /// Maps a list of access packages ids to list of <see cref="AccessPackageFE"/>
        /// </summary>
        /// <param name="accessPackageIds">List of access package ids to map</param>
        /// <param name="languageCode">Language code</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public async Task<List<AccessPackageFE>> EnrichAccessPackages(IEnumerable<string> accessPackageIds, string languageCode, CancellationToken cancellationToken = default)
        {
            if (!accessPackageIds.Any())
            {
                return [];
            }

            var accessPackageSearchMatches = await _accessPackageClient.GetAccessPackageSearchMatches(languageCode, string.Empty, null);
            List<AccessPackage> usedAccessPackages = accessPackageSearchMatches
                .Select(x => x.Object)
                .Where(package => accessPackageIds.Contains(package.Urn))
                .ToList();

            return await MapToAccessPackagesFE(usedAccessPackages, cancellationToken);
        }

        /// <summary>
        /// Maps access packages to <see cref="AccessPackageFE"/>. Package resources are mapped from the data Access
        /// Management provides, with only the owner logo looked up, since a package can hold hundreds of resources.
        /// </summary>
        /// <param name="accessPackages">The access packages to map</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public async Task<List<AccessPackageFE>> MapToAccessPackagesFE(IEnumerable<AccessPackage> accessPackages, CancellationToken cancellationToken = default)
        {
            List<AccessPackage> packages = accessPackages?.Where(package => package != null).ToList() ?? [];
            Dictionary<string, OrgData> orgs = await _altinnCdnService.GetOrgData(cancellationToken);

            return packages
                .Select(package => AccessPackageFE.FromAccessPackage(package, ResourceUtils.MapToServiceResourcesFE(package.Resources, orgs)))
                .ToList();
        }

        /// <summary>
        /// Maps Access Management resources to <see cref="ServiceResourceFE"/> from the data Access Management provides,
        /// with only the owner logo looked up.
        /// </summary>
        /// <param name="resources">Resources from Access Management</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public async Task<List<ServiceResourceFE>> MapToServiceResourcesFE(IEnumerable<ResourceAM> resources, CancellationToken cancellationToken = default)
        {
            Dictionary<string, OrgData> orgs = await _altinnCdnService.GetOrgData(cancellationToken);
            return ResourceUtils.MapToServiceResourcesFE(resources, orgs);
        }

        /// <summary>
        /// Maps a list of rights to lists of <see cref="ServiceResourceFE"/> and <see cref="AccessPackageFE"/>
        /// </summary>
        /// <param name="rights">List of rights</param>
        /// <param name="accessPackages">List of access packages</param>
        /// <param name="languageCode">Language code</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        public async Task<RegisteredSystemRightsFE> MapRightsToFrontendObjects(IEnumerable<Right> rights, IEnumerable<RegisteredSystemAccessPackage> accessPackages, string languageCode, CancellationToken cancellationToken = default)
        {
            List<string> resourceIds = ResourceUtils.GetResourceIdsFromRights(rights);
            List<string> accessPackageIds = ResourceUtils.GetAccessPackageIdsFromRights(accessPackages);

            return new()
            {
                Resources = await EnrichResources(resourceIds, languageCode, cancellationToken),
                AccessPackages = await EnrichAccessPackages(accessPackageIds, languageCode, cancellationToken),
            };
        }
    }
}

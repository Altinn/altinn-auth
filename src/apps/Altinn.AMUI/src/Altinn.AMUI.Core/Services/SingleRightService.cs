using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.AccessPackage.Frontend;
using Altinn.AMUI.Core.Models.Common;
using Altinn.AMUI.Core.Models.Common.Frontend;
using Altinn.AMUI.Core.Models.ResourceRegistry.Frontend;
using Altinn.AMUI.Core.Models.SingleRight;
using Altinn.AMUI.Core.Models.SingleRight.Frontend;
using Altinn.AMUI.Core.Services.Interfaces;

namespace Altinn.AMUI.Core.Services
{
    /// <inheritdoc />
    public class SingleRightService : ISingleRightService
    {
        private readonly IResourceService _resourceService;
        private readonly IResourceRegistryClient _resourceRegistryClient;
        private readonly ISingleRightClient _singleRightClient;
        private readonly IAltinnCdnService _altinnCdnService;
        private readonly ISystemUserRightsResolver _systemUserRightsResolver;

        /// <summary>
        /// Initializes a new instance of the <see cref="SingleRightService"/> class.
        /// </summary>
        /// <param name="resourceService">The resource service.</param>
        /// <param name="resourceRegistryClient">The resource registry client.</param>
        /// <param name="singleRightClient">The single rights client.</param>
        /// <param name="altinnCdnService">The Altinn CDN service, used to look up resource owner logos.</param>
        /// <param name="systemUserRightsResolver">Resolves which system users have rights fixed by the vendor.</param>
        public SingleRightService(IResourceService resourceService, IResourceRegistryClient resourceRegistryClient, ISingleRightClient singleRightClient, IAltinnCdnService altinnCdnService, ISystemUserRightsResolver systemUserRightsResolver)
        {
            _resourceService = resourceService;
            _resourceRegistryClient = resourceRegistryClient;
            _singleRightClient = singleRightClient;
            _altinnCdnService = altinnCdnService;
            _systemUserRightsResolver = systemUserRightsResolver;
        }

        /// <inheritdoc />
        public async Task<List<RightCheck>> DelegationCheck(Guid from, string resource, CancellationToken cancellationToken = default)
        {
            ResourceCheckDto delegationCheckResult = await _singleRightClient.GetDelegationCheck(from, resource, cancellationToken);
            List<RightCheck> actions = delegationCheckResult.Rights.ToList();

            return actions;
        }

        /// <inheritdoc />
        public async Task<List<Models.SingleRight.Right>> GetResourceRightsMeta(string resource, string languageCode, CancellationToken cancellationToken = default)
        {
            return await _resourceRegistryClient.GetResourceRights(resource, languageCode, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<HttpResponseMessage> Delegate(Guid party, Guid from, Guid to, string resource, List<string> actionKeys, CancellationToken cancellationToken = default)
        {
            return await _singleRightClient.CreateSingleRightsAccess(party, to, from, resource, actionKeys, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<List<ResourceDelegation>> GetDelegatedResources(string languageCode, Guid party, Guid from, Guid? to, CancellationToken cancellationToken = default)
        {
            List<ResourcePermission> resourcePermissions = await _singleRightClient.GetDelegatedResources(languageCode, party, from, to, cancellationToken);

            List<ResourceDelegation> delegationsFE = new List<ResourceDelegation>();

            Dictionary<string, ServiceResourceFE> resources = await _resourceService.GetResourcesFE(
                resourcePermissions.Select(permission => permission.Resource?.RefId),
                languageCode,
                cancellationToken);

            foreach (var resourcePermission in resourcePermissions)
            {
                var resourceId = resourcePermission.Resource?.RefId;

                if (!string.IsNullOrEmpty(resourceId) && resources.TryGetValue(resourceId, out ServiceResourceFE resourceFE))
                {
                    delegationsFE.Add(new ResourceDelegation(resourceFE, PermissionFE.FromPermissions(resourcePermission.Permissions)));
                }
            }

            await _systemUserRightsResolver.ApplyVendorFixedRights(party, delegationsFE.SelectMany(d => d.Permissions).FlattenParties());
            return delegationsFE;
        }

        /// <inheritdoc />
        public async Task<ResourceRightFE> GetDelegatedResourceRights(string languageCode, Guid party, Guid from, Guid to, string resource, CancellationToken cancellationToken = default)
        {
            ResourceRight resourceRight = await _singleRightClient.GetDelegatedResourceRights(languageCode, party, from, to, resource, cancellationToken);
            if (resourceRight == null)
            {
                return null;
            }

            Dictionary<string, OrgData> orgs = await _altinnCdnService.GetOrgData(cancellationToken);
            ServiceResourceFE resourceFE = resourceRight.Resource == null ? null : ResourceUtils.MapToServiceResourceFE(resourceRight.Resource, orgs);
            return ResourceRightFE.FromResourceRight(resourceRight, resourceFE);
        }

        /// <inheritdoc />
        public async Task<HttpResponseMessage> RevokeResourceAccess(Guid party, Guid from, Guid to, string resourceId, CancellationToken cancellationToken = default)
        {
            return await _singleRightClient.RevokeResourceDelegation(party, from, to, resourceId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<HttpResponseMessage> UpdateResourceAccess(Guid party, Guid to, Guid from, string resourceId, List<string> actionKeys, CancellationToken cancellationToken = default)
        {
            return await _singleRightClient.UpdateSingleRightsAccess(party, to, from, resourceId, actionKeys, cancellationToken);
        }
    }
}

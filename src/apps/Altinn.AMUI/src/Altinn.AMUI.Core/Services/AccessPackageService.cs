using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.AccessPackage;
using Altinn.AMUI.Core.Models.AccessPackage.Frontend;
using Altinn.AMUI.Core.Models.Common;
using Altinn.AMUI.Core.Models.Common.Frontend;
using Altinn.AMUI.Core.Services.Interfaces;

namespace Altinn.AMUI.Core.Services
{
    /// <inheritdoc />
    public class AccessPackageService : IAccessPackageService
    {
        private readonly IAccessPackageClient _accessPackageClient;
        private readonly ResourceHelper _resourceHelper;
        private readonly ISystemUserRightsResolver _systemUserRightsResolver;

        /// <summary>
        /// Initializes a new instance of the <see cref="AccessPackageService"/> class.
        /// </summary>
        /// <param name="accessPackageClient">The access package client.</param>
        /// <param name="resourceHelper">The resource helper, used to enrich package resources.</param>
        /// <param name="systemUserRightsResolver">Resolves which system users have rights fixed by the vendor.</param>
        public AccessPackageService(IAccessPackageClient accessPackageClient, ResourceHelper resourceHelper, ISystemUserRightsResolver systemUserRightsResolver)
        {
            _accessPackageClient = accessPackageClient;
            _resourceHelper = resourceHelper;
            _systemUserRightsResolver = systemUserRightsResolver;
        }

        /// <inheritdoc />
        public async Task<List<AccessAreaFE>> GetSearch(string languageCode, string searchString, string typeName, IEnumerable<string> resourceProviderCodes = null, CancellationToken cancellationToken = default)
        {
            IEnumerable<SearchObject<AccessPackage>> searchMatches = await _accessPackageClient.GetAccessPackageSearchMatches(languageCode, searchString, typeName, resourceProviderCodes, cancellationToken);
            List<AccessPackageFE> packages = await _resourceHelper.MapToAccessPackagesFE(searchMatches.Select(match => match.Object), cancellationToken);

            List<AccessAreaFE> sortedAreas = new List<AccessAreaFE>();

            foreach (AccessPackageFE package in packages)
            {
                int premadeAreaIndex = sortedAreas.FindIndex(area => area.Id == package.Area.Id);

                if (premadeAreaIndex < 0)
                {
                    sortedAreas.Add(new AccessAreaFE(package.Area, new List<AccessPackageFE> { package }));
                }
                else
                {
                    sortedAreas[premadeAreaIndex].AccessPackages.Add(package);
                }
            }

            return sortedAreas;
        }

        /// <inheritdoc/>
        public async Task<Dictionary<Guid, List<PackagePermissionFE>>> GetDelegations(Guid party, Guid? to, Guid? from, string languageCode, CancellationToken cancellationToken = default)
        {
            PaginatedResult<PackagePermission> paginatedAccesses = await _accessPackageClient.GetAccessPackageAccesses(party, to, from, languageCode, cancellationToken);
            List<PackagePermissionFE> accesses = paginatedAccesses.Items.Select(PackagePermissionFE.FromPackagePermission).ToList();
            await _systemUserRightsResolver.ApplyVendorFixedRights(party, accesses.SelectMany(a => a.Permissions).FlattenParties());

            var sortedAccesses = new Dictionary<Guid, List<PackagePermissionFE>>();
            foreach (PackagePermissionFE access in accesses)
            {
                Guid areaId = access.Package.AreaId;

                if (!sortedAccesses.ContainsKey(areaId))
                {
                    sortedAccesses.Add(areaId, new List<PackagePermissionFE> { access });
                }
                else
                {
                    sortedAccesses[areaId].Add(access);
                }
            }

            return sortedAccesses;
        }

        /// <inheritdoc />
        public async Task<AccessPackageFE> GetSinglePackagePermission(Guid party, Guid? to, Guid? from, Guid packageId, string languageCode, CancellationToken cancellationToken = default)
        {
            var package = await GetAccessPackageById(languageCode, packageId, cancellationToken);
            if (package == null)
            {
                return null;
            }
            else
            {
                // The package-id filter of the GetAccessPackageAccesses method is 
                // currently not implemented on the backend so we have to do a 
                // manual filter until it is fixed
                PaginatedResult<PackagePermission> paginatedAccesses = await _accessPackageClient.GetAccessPackageAccesses(party, to, from, languageCode, cancellationToken);
                var packagePermissions = paginatedAccesses.Items.FirstOrDefault(x => x.Package.Id == packageId);
                AccessPackageFE packageFE = (await _resourceHelper.MapToAccessPackagesFE([package], cancellationToken)).Single();
                packageFE.Permissions = PermissionFE.FromPermissions(packagePermissions?.Permissions);
                await _systemUserRightsResolver.ApplyVendorFixedRights(party, packageFE.Permissions.FlattenParties());
                return packageFE;
            }
        }

        /// <inheritdoc />
        public async Task<AccessPackage> GetAccessPackageById(string languageCode, Guid packageId, CancellationToken cancellationToken = default)
        {
            return await _accessPackageClient.GetAccessPackageById(languageCode, packageId, cancellationToken);
        }

        /// <inheritdoc />
        public Task<HttpResponseMessage> RevokeAccessPackage(Guid from, Guid to, Guid party, string packageId, CancellationToken cancellationToken = default)
        {
            return _accessPackageClient.RevokeAccessPackage(from, to, party, packageId, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<HttpResponseMessage> CreateDelegation(Guid party, Guid to, Guid from, string packageId, CancellationToken cancellationToken = default)
        {
            return await _accessPackageClient.CreateAccessPackageDelegation(party, to, from, packageId, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<List<DelegationCheck>> DelegationCheck(Guid party, CancellationToken cancellationToken = default)
        {
            var checksPaginated = await _accessPackageClient.AccessPackageDelegationCheck(party, cancellationToken);
            return checksPaginated.Items?.ToList() ?? new List<DelegationCheck>();
        }
    }
}

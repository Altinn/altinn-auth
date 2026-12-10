using Altinn.AMUI.Core.Models;
using Altinn.AMUI.Core.Models.AccessPackage;
using Altinn.AMUI.Core.Models.Common;

namespace Altinn.AMUI.Core.ClientInterfaces
{
    /// <summary>
    /// Interface for client to integrate with access package metadata
    /// </summary>
    public interface IAccessPackageClient
    {
        /// <summary>
        /// Retrieve result of a search in all access packages. If no parameters are given, all access packages are returned
        /// </summary>
        /// <param name="languageCode">the language to use in texts returned and searched in</param>
        /// <param name="searchString">the text to be searched for</param>
        /// <param name="typeName">Package type name (e.g. Organization, Person).</param>
        /// <param name="resourceProviderCodes">Service owner org codes. When set, only packages with resources from these service owners are returned</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of access packages matching the search parameters</returns>
        Task<IEnumerable<SearchObject<AccessPackage>>> GetAccessPackageSearchMatches(string languageCode, string searchString, string typeName, IEnumerable<string> resourceProviderCodes = null, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Gets all access package delegations from someone to someone (or multiple someones)
        /// </summary>
        /// <param name="party">The uuid of the party who is asking for the delegations</param>
        /// <param name="to">The uuid of the party who has received the delegated access packages (or empty, if delegations to all parties are to bbe returned)</param>
        /// <param name="from">The uuid of the party whose accesses have been delegated (or empty, if delegations from all parties are to be returned)</param>
        /// <param name="languageCode">The code of the language on which texts are to be returned</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of all access package delegations</returns>
        Task<PaginatedResult<PackagePermission>> GetAccessPackageAccesses(Guid party, Guid? to, Guid? from, string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        ///    Creates a new delegation of an access package
        /// </summary>
        /// <param name="party">The party that is performing the access delegation</param>
        /// <param name="to">The id of the right holder that will receive the access</param>
        /// <param name="from">The id of the party that the rightholder will be granted access on behalf of</param>
        /// <param name="packageId">The id of the package to be delegated</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task<HttpResponseMessage> CreateAccessPackageDelegation(Guid party, Guid to, Guid from, string packageId, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Revokes access to a given package for a right holder (to) on behalf of a party (from)
        /// </summary>
        /// <param name="from">The party which has granted access to the package to the right holder</param>
        /// <param name="to">The right holder which currently has access to the access package</param>
        /// <param name="party">The party that is performing the action</param>
        /// <param name="packageId">The access package which the right holder is to lose access to on behalf of the given party (from)</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A HttpResponseMessage denoting whether or not the action was successful.</returns>
        Task<HttpResponseMessage> RevokeAccessPackage(Guid from, Guid to, Guid party, string packageId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetch a single access package by id
        /// </summary>
        /// <param name="languageCode">the language to use in texts returned</param>
        /// <param name="packageId">the id of the package</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The access package</returns>
        Task<AccessPackage> GetAccessPackageById(string languageCode, Guid packageId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets delegation check status for all access packages on behalf of the specified party.
        /// </summary>
        /// <param name="party">The party to check delegation for (reportee)</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Paginated delegation check results for all packages</returns>
        Task<PaginatedResult<DelegationCheck>> AccessPackageDelegationCheck(Guid party, CancellationToken cancellationToken = default);
    }
}

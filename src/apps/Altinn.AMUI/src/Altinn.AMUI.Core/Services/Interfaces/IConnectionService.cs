using Altinn.AMUI.Core.Models.Connections;
using Altinn.AMUI.Core.Models.User;
using Altinn.AMUI.Core.Models.User.Frontend;

namespace Altinn.AMUI.Core.Services.Interfaces
{
    /// <summary>
    /// Service for delegations
    /// </summary>
    public interface IConnectionService
    {
        /// <summary>
        /// Checks that a person with the provided person identifier (SSN or username) and lastname exists. If they do, the person's partyUuid is returned.
        /// </summary>
        /// <param name="personIdentifier">The ssn or username of the user</param>
        /// <param name="lastname">The last name of the user</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The person's partyUuid if personIdentifier and lastname correspond to the same person. Returns null if matching person is not found</returns>
        Task<Guid?> ValidatePerson(string personIdentifier, string lastname, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Revokes all rights associated with a right holder by revoking their status as a right holder for another party.
        /// </summary>
        /// <param name="party">The GUID identifying the party for which to revoke right holders.</param>
        /// <param name="from">The GUID identifying the party from which to revoke right holders.</param>
        /// <param name="to">The GUID identifying the party to which to revoke right holders.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>HttpResponseMessage indicating whether the action was successful.</returns>
        Task<HttpResponseMessage> RevokeRightHolderConnection(Guid party, Guid? from, Guid? to, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Deletes a system user owned by the party, together with all its assignments and client delegations.
        /// </summary>
        /// <param name="party">The GUID identifying the party that owns the system user.</param>
        /// <param name="systemUser">The GUID identifying the system user to delete.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task DeleteSystemUser(Guid party, Guid systemUser, CancellationToken cancellationToken = default);

        /// <summary>
        /// Adds an existing party (typically an organization) as a right holder to the reportee party.
        /// </summary>
        /// <param name="partyUuid">The uuid of the reportee party</param>
        /// <param name="rightholderPartyUuid">The uuid of the party that will become a rightHolder</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The guid of the newly added rightholder</returns>
        Task<Guid> AddReporteeRightHolderConnection(Guid partyUuid, Guid rightholderPartyUuid, CancellationToken cancellationToken = default);

        /// <summary>
        /// Adds a person, identified by person identifier (ssn or username) and last name, as a right holder to the reportee party.
        /// </summary>
        /// <param name="partyUuid">The uuid of the reportee party</param>
        /// <param name="personInput">The person identifier and last name of the person that will become a rightHolder</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The guid of the newly added rightholder</returns>
        /// <exception cref="ArgumentException">Thrown when the person input is incomplete or the person identifier is invalid.</exception>
        Task<Guid> AddReporteePersonRightHolderConnection(Guid partyUuid, PersonInput personInput, CancellationToken cancellationToken = default);

        /// <summary>
        /// Endpoint for getting all right holders for a given party, from a given party to a given party.
        /// </summary>
        /// <param name="party">The uuid of the reportee party</param>
        /// <param name="from">The uuid of the party from which to get right holders</param>
        /// <param name="to">The uuid of the party to which to get right holders</param>
        /// <param name="includeClientDelegations">Whether to include client delegations in the response.</param>
        /// <param name="includeAgentConnections">Whether to include agent connections in the response.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns> A list of RightHolderInfo </returns>
        Task<List<ConnectionFE>> GetConnections(
            Guid party,
            Guid? from,
            Guid? to,
            bool includeClientDelegations = true,
            bool includeAgentConnections = true,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets simplified connections for a party.
        /// This is a limited endpoint for instance admins without full admin access.
        /// </summary>
        /// <param name="party">The party UUID.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of simplified connections.</returns>
        Task<List<SimplifiedConnectionFE>> GetSimplifiedConnections(Guid party, CancellationToken cancellationToken = default);
    }
}

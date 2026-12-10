using System.Collections.Generic;
using System.Net.Http;
using Altinn.AMUI.Core.Models.ClientDelegation;
using Altinn.AMUI.Core.Models.ClientDelegation.Frontend;
using Altinn.AMUI.Core.Models.Common;
using Altinn.AMUI.Core.Models.Connections;

namespace Altinn.AMUI.Core.Services.Interfaces
{
    /// <summary>
    /// Service for client operations.
    /// </summary>
    public interface IClientService
    {
        /// <summary>
        /// Gets clients delegated to the authenticated user, optionally filtered by provider(s).
        /// </summary>
        /// <param name="languageCode">Language code used when looking up resource names.</param>
        /// <param name="provider">Optional provider party uuids.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A collection of providers and their delegated clients.</returns>
        Task<IEnumerable<MyClientDelegationFE>> GetMyClients(string languageCode, List<Guid> provider = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes a provider relationship for the authenticated user, including delegated client access.
        /// </summary>
        /// <param name="provider">The provider party uuid.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task RemoveMyClientProvider(Guid provider, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes delegated access packages for the authenticated user from a specific client via a provider.
        /// </summary>
        /// <param name="provider">The provider party uuid.</param>
        /// <param name="from">The client party uuid.</param>
        /// <param name="payload">Delegation payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task RemoveMyClientAccessPackages(Guid provider, Guid from, DelegationBatchInputDto payload, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the clients for the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="languageCode">Language code used when looking up resource names.</param>
        /// <param name="roles">Optional list of role identifiers to filter by.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A collection of clients.</returns>
        Task<IEnumerable<ClientDelegationFE>> GetClients(Guid party, string languageCode, List<string> roles = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the agents for the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="languageCode">Language code used when looking up resource names.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A collection of agents.</returns>
        Task<IEnumerable<AgentDelegationFE>> GetAgents(Guid party, string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the access packages delegated to an agent via the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="to">The agent party uuid.</param>
        /// <param name="languageCode">Language code used when looking up resource names.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A collection of clients with delegated access packages.</returns>
        Task<IEnumerable<ClientDelegationFE>> GetAgentAccessPackages(Guid party, Guid to, string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the access packages delegated from a client via the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="from">The client party uuid.</param>
        /// <param name="languageCode">Language code used when looking up resource names.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A collection of agents with delegated access packages.</returns>
        Task<IEnumerable<AgentDelegationFE>> GetClientAccessPackages(Guid party, Guid from, string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Adds access packages for an agent via the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="from">The client party uuid.</param>
        /// <param name="to">The agent party uuid.</param>
        /// <param name="payload">Delegation payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of delegated access packages.</returns>
        Task<List<DelegationDto>> AddAgentAccessPackages(Guid party, Guid from, Guid to, DelegationBatchInputDto payload, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes access packages for an agent via the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="from">The client party uuid.</param>
        /// <param name="to">The agent party uuid.</param>
        /// <param name="payload">Delegation payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task RemoveAgentAccessPackages(Guid party, Guid from, Guid to, DelegationBatchInputDto payload, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the resources delegated to an agent via the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="to">The agent party uuid.</param>
        /// <param name="languageCode">Language code used when looking up resource names.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A collection of clients with delegated resources.</returns>
        Task<IEnumerable<ClientDelegationFE>> GetAgentResources(Guid party, Guid to, string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the resources delegated from a client via the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="from">The client party uuid.</param>
        /// <param name="languageCode">Language code used when looking up resource names.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A collection of agents with delegated resources.</returns>
        Task<IEnumerable<AgentDelegationFE>> GetClientResources(Guid party, Guid from, string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Adds resources for an agent via the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="from">The client party uuid.</param>
        /// <param name="to">The agent party uuid.</param>
        /// <param name="payload">Resource delegation payload, holding resource registry ids.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of delegated resources.</returns>
        Task<List<ResourceDelegationDto>> AddAgentResources(Guid party, Guid from, Guid to, ResourceDelegationBatchInputDto payload, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes resources for an agent via the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="from">The client party uuid.</param>
        /// <param name="to">The agent party uuid.</param>
        /// <param name="payload">Resource delegation payload, holding resource registry ids.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task RemoveAgentResources(Guid party, Guid from, Guid to, ResourceDelegationBatchInputDto payload, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes delegated resources for the authenticated user from a specific client via a provider.
        /// </summary>
        /// <param name="provider">The provider party uuid.</param>
        /// <param name="from">The client party uuid.</param>
        /// <param name="payload">Resource delegation payload, holding resource registry ids.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task RemoveMyClientResources(Guid provider, Guid from, ResourceDelegationBatchInputDto payload, CancellationToken cancellationToken = default);

        /// <summary>
        /// Adds an existing party (typically an organization) as a new agent for the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="to">The agent party uuid.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The created assignment.</returns>
        Task<AssignmentDto> AddAgent(Guid party, Guid to, CancellationToken cancellationToken = default);

        /// <summary>
        /// Adds a person, identified by person identifier (ssn or username) and last name, as a new agent for the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="personInput">The person identifier and last name of the person to add.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The created assignment.</returns>
        /// <exception cref="ArgumentException">Thrown when the person input is incomplete or the person identifier is invalid.</exception>
        Task<AssignmentDto> AddPersonAgent(Guid party, PersonInput personInput, CancellationToken cancellationToken = default);

        /// <summary>
        /// Removes an agent for the specified party.
        /// </summary>
        /// <param name="party">The party uuid to query for.</param>
        /// <param name="to">The agent party uuid.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task RemoveAgent(Guid party, Guid to, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes a system user owned by the party, together with all its assignments and client delegations.
        /// </summary>
        /// <param name="party">The party uuid that owns the system user.</param>
        /// <param name="systemUser">The system user uuid.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task DeleteSystemUser(Guid party, Guid systemUser, CancellationToken cancellationToken = default);
    }
}

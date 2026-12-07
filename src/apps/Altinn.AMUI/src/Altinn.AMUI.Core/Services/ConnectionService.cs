using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.Common.Frontend;
using Altinn.AMUI.Core.Models.Connections;
using Altinn.AMUI.Core.Models.User;
using Altinn.AMUI.Core.Models.User.Frontend;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.Register.Contracts.V1;
using Microsoft.Extensions.Logging;

namespace Altinn.AMUI.Core.Services
{
    /// <summary>
    /// Service that integrates with the delegation client. Processes and maps the required data to the frontend model
    /// </summary>
    public class ConnectionService : IConnectionService
    {
        private readonly IConnectionClient _connectionClient;
        private readonly IRegisterClient _registerClient;
        private readonly ISystemUserRightsResolver _systemUserRightsResolver;
        private readonly ILogger<ConnectionService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionService"/> class.
        /// </summary>
        /// <param name="registerClient">handler for register client</param>
        /// <param name="connectionClient">handler for right holder client</param>
        /// <param name="systemUserRightsResolver">resolves which system users have rights locked by the vendor</param>
        /// <param name="logger">logger for logging messages</param>
        public ConnectionService(
            IRegisterClient registerClient,
            IConnectionClient connectionClient,
            ISystemUserRightsResolver systemUserRightsResolver,
            ILogger<ConnectionService> logger)
        {
            _registerClient = registerClient;
            _connectionClient = connectionClient;
            _systemUserRightsResolver = systemUserRightsResolver;
            _logger = logger;
        }

        /// <inheritdoc/>
        public async Task<Guid?> ValidatePerson(string personIdentifier, string lastname, CancellationToken cancellationToken = default)
        {
            string personIdentifierCleaned = personIdentifier.Trim().Replace("\"", string.Empty);
            string lastnameCleaned = lastname.Trim().Replace("\"", string.Empty);

            if (string.IsNullOrWhiteSpace(personIdentifierCleaned) || string.IsNullOrWhiteSpace(lastnameCleaned))
            {
                return null;
            }

            if (!PersonIdentifierUtils.IsValidPersonIdentifier(personIdentifierCleaned))
            {
                return null;
            }

            Person person = await _registerClient.GetPerson(personIdentifierCleaned, lastnameCleaned, cancellationToken);

            if (person == null)
            {
                return null;
            }

            Party personParty = await _registerClient.GetPartyForPerson(personIdentifierCleaned, cancellationToken);

            return personParty?.PartyUuid;
        }

        /// <inheritdoc/>
        public async Task<HttpResponseMessage> RevokeRightHolderConnection(Guid party, Guid? from, Guid? to, CancellationToken cancellationToken = default)
        {
            HttpResponseMessage response = await _connectionClient.RevokeRightHolderConnection(party, from, to, cancellationToken);
            return response;
        }

        /// <inheritdoc/>
        public async Task DeleteSystemUser(Guid party, Guid systemUser, CancellationToken cancellationToken = default)
        {
            await _connectionClient.DeleteSystemUser(party, systemUser, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<Guid> AddReporteeRightHolderConnection(Guid partyUuid, Guid rightholderPartyUuid, CancellationToken cancellationToken = default)
        {
            return await _connectionClient.PostNewRightHolderConnection(partyUuid, rightholderPartyUuid, cancellationToken: cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<Guid> AddReporteePersonRightHolderConnection(Guid partyUuid, PersonInput personInput, CancellationToken cancellationToken = default)
        {
            PersonInput cleanedInput = PersonIdentifierUtils.CleanPersonInput(personInput);
            return await _connectionClient.PostNewRightHolderConnection(partyUuid, null, cleanedInput, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<List<ConnectionFE>> GetConnections(
            Guid party,
            Guid? from,
            Guid? to,
            bool includeClientDelegations = true,
            bool includeAgentConnections = true,
            CancellationToken cancellationToken = default)
        {
            try
            {
                List<Connection> connections = await _connectionClient.GetConnections(
                    party,
                    from,
                    to,
                    includeClientDelegations,
                    includeAgentConnections,
                    cancellationToken);
                List<ConnectionFE> result = connections?.Select(ConnectionFE.FromConnection).ToList();
                await _systemUserRightsResolver.ApplyRightsLocks(party, result.FlattenParties());
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed fetching rightholders for {PartyUuid}", party);
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<List<SimplifiedConnectionFE>> GetSimplifiedConnections(Guid party, CancellationToken cancellationToken = default)
        {
            List<SimplifiedConnection> connections = await _connectionClient.GetSimplifiedConnections(party, cancellationToken);
            return connections?.Select(SimplifiedConnectionFE.FromSimplifiedConnection).ToList();
        }
    }
}

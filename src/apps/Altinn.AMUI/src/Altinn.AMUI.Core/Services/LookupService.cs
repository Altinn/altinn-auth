using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Models.Common.Frontend;
using Altinn.AMUI.Core.Models.Profile;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.Register.Contracts.V1;

namespace Altinn.AMUI.Core.Services
{
    /// <summary>
    /// Service that integrates with platform clients to lookup processes and maps the required data to the frontend model
    /// </summary>
    public class LookupService : ILookupService
    {
        private readonly IRegisterClient _registerClient;

        /// <summary>
        /// Initializes a new instance of the <see cref="LookupService"/> class.
        /// </summary>
        /// <param name="registerClient">Client wrapper for platform register</param>
        public LookupService(IRegisterClient registerClient)
        {
            _registerClient = registerClient;
        }

        /// <inheritdoc/>        
        public async Task<PartyFE> GetPartyForOrganization(string organizationNumber, CancellationToken cancellationToken = default)
        {
            Party party = await _registerClient.GetPartyForOrganization(organizationNumber, cancellationToken);
            return PartyFE.FromRegisterParty(party);
        }

        /// <inheritdoc/>
        public async Task<PartyFE> GetPartyFromLoggedInUser(Guid userUuid, CancellationToken cancellationToken = default)
        {
            return await GetPartyByUUID(userUuid, cancellationToken);
        }

        private async Task<PartyFE> GetPartyByUUID(Guid uuid, CancellationToken cancellationToken)
        {
            Altinn.Register.Contracts.Party partyFromRegistry = await _registerClient.GetParty(uuid, cancellationToken);

            return PartyFE.FromRegisterParty(partyFromRegistry);
        }
    }
}

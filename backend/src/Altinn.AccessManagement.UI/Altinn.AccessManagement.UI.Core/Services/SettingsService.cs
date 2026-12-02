using Altinn.AccessManagement.UI.Core.ClientInterfaces;
using Altinn.AccessManagement.UI.Core.Models.Profile;
using Altinn.AccessManagement.UI.Core.Services.Interfaces;
using Altinn.Authorization.ProblemDetails;

namespace Altinn.AccessManagement.UI.Core.Services
{
    /// <summary>
    /// Service that integrates with platform clients to fetch and edit settings of a profile
    /// </summary>
    public class SettingsService : ISettingsService
    {
        private readonly IProfileClient _profileClient;

        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsService"/> class.
        /// </summary>
        /// <param name="profileClient">profile client</param>
        public SettingsService(IProfileClient profileClient)
        {
            _profileClient = profileClient;
        }

        /// <inheritdoc/>        
        public async Task<List<NotificationAddressResponse>> GetOrganisationNotificationAddresses(string orgNumber, CancellationToken cancellationToken = default)
        {
            return await _profileClient.GetOrgNotificationAddresses(orgNumber, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<Result<NotificationAddressResponse>> PostNewOrganisationNotificationAddress(string orgNumber, NotificationAddressModel notificationAddress, CancellationToken cancellationToken = default)
        {
            return await _profileClient.PostNewOrganisationNotificationAddress(orgNumber, notificationAddress, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<Result<NotificationAddressResponse>> DeleteOrganisationNotificationAddress(string orgNumber, int notificationAddressId, CancellationToken cancellationToken = default)
        {
            return await _profileClient.DeleteOrganisationNotificationAddress(orgNumber, notificationAddressId, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<Result<NotificationAddressResponse>> UpdateOrganisationNotificationAddress(string orgNumber, int notificationAddressId, NotificationAddressModel notificationAddress, CancellationToken cancellationToken = default)
        {
            return await _profileClient.UpdateOrganisationNotificationAddress(orgNumber, notificationAddressId, notificationAddress, cancellationToken);
        }
    }
}

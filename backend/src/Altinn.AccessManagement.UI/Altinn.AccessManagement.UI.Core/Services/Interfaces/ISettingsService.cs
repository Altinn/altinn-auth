using Altinn.AccessManagement.UI.Core.Models.Profile;
using Altinn.Authorization.ProblemDetails;

namespace Altinn.AccessManagement.UI.Core.Services.Interfaces
{
    /// <summary>
    /// Service for fetching and changing the settings of a given profile
    /// </summary>
    public interface ISettingsService
    {
        /// <summary>
        /// Gets the notification addresses for an organization based on the organization number
        /// </summary>
        /// <param name="orgNumber">The organization number</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>
        /// List of notification addresses
        /// </returns>
        Task<List<NotificationAddressResponse>> GetOrganisationNotificationAddresses(string orgNumber, CancellationToken cancellationToken = default);

        /// <summary>
        /// Posts a new notification address for a given organization
        /// </summary>
        /// <param name="orgNumber">The organization number</param>
        /// <param name="notificationAddress">The new address to be added</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>
        /// The created notification address
        /// </returns>
        Task<Result<NotificationAddressResponse>> PostNewOrganisationNotificationAddress(string orgNumber, NotificationAddressModel notificationAddress, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes a notification address for a given organization
        /// </summary>
        /// <param name="orgNumber">The organization number</param>
        /// <param name="notificationAddressId">The id of the address to be deleted</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>
        /// The deleted notification address
        /// </returns>
        Task<Result<NotificationAddressResponse>> DeleteOrganisationNotificationAddress(string orgNumber, int notificationAddressId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Updates a notification address for a given organization
        /// </summary>
        /// <param name="orgNumber">The organization number</param>
        /// <param name="notificationAddressId">The id of the address to be updated</param>
        /// <param name="notificationAddress">The updated address</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>
        /// The updated notification address
        /// </returns>
        Task<Result<NotificationAddressResponse>> UpdateOrganisationNotificationAddress(string orgNumber, int notificationAddressId, NotificationAddressModel notificationAddress, CancellationToken cancellationToken = default);
    }
}

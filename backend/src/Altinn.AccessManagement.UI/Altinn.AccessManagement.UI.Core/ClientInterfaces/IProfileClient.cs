using Altinn.AccessManagement.UI.Core.Models.Profile;
using Altinn.Authorization.ProblemDetails;

namespace Altinn.AccessManagement.UI.Core.ClientInterfaces
{
    /// <summary>
    /// Interface for client wrapper for integration with profile endpoints in access management component
    /// </summary>
    public interface IProfileClient
    {
        /// <summary>
        /// Gets the user's preferences from altinn profile
        /// </summary>
        /// <param name="userId">The user id of the user</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>users preferred settings</returns>
        Task<UserProfile> GetUserProfile(int userId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the user's profile settings from altinn profile
        /// </summary>
        /// <param name="uuid">The uuid of the user</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>users profile settings</returns>
        Task<UserProfile> GetUserProfile(Guid uuid, CancellationToken cancellationToken = default);

        /// <summary>
        /// Updates the current user's profile settings in altinn profile
        /// </summary>
        /// <param name="settingsChange">the settings to be changed. Can be the full object or a partial one</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>users profile settings</returns>
        Task<ProfileSettingPreference> PatchCurrentUserProfileSetting(ProfileSettingPreference settingsChange, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the organization's notification addresses from altinn profile
        /// </summary>
        /// <param name="orgNumber">The organization number of the organization</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of addresses</returns>
        Task<List<NotificationAddressResponse>> GetOrgNotificationAddresses(string orgNumber, CancellationToken cancellationToken = default);

        /// <summary>
        /// Posts a new notification address for a given organization
        /// </summary>
        /// <param name="orgNumber">The organization number of the organization</param>
        /// <param name="notificationAddress">The notification address to be created</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of addresses</returns>
        Task<Result<NotificationAddressResponse>> PostNewOrganisationNotificationAddress(string orgNumber, NotificationAddressModel notificationAddress, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes a notification address for a given organization
        /// </summary>
        /// <param name="orgNumber">The organization number of the organization</param>
        /// <param name="notificationAddressId">The id of the notification address to be deleted</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of addresses</returns>
        Task<Result<NotificationAddressResponse>> DeleteOrganisationNotificationAddress(string orgNumber, int notificationAddressId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Updates a notification address for a given organization
        /// </summary>
        /// <param name="orgNumber">The organization number of the organization</param>
        /// <param name="notificationAddressId">The id of the notification address to be changed</param>
        /// <param name="notificationAddress">The updated notification address</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of addresses</returns>
        Task<Result<NotificationAddressResponse>> UpdateOrganisationNotificationAddress(string orgNumber, int notificationAddressId, NotificationAddressModel notificationAddress, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the user's favorite profile group from altinn profile
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A ProfileGroup containing the users favorite parties</returns>
        Task<ProfileGroup> GetFavoriteProfileGroup(CancellationToken cancellationToken = default);

        /// <summary>
        /// Adds a partyUuid to the user's favorite profile group in altinn profile
        /// </summary>
        /// <param name="partyUuid">The uuid of the party to add</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns></returns>
        Task AddPartyUuidToFavorites(Guid partyUuid, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes a partyUuid from the user's favorite profile group in altinn profile
        /// </summary>
        /// <param name="partyUuid">The uuid of the party to remove</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns></returns>
        Task DeletePartyUuidFromFavorites(Guid partyUuid, CancellationToken cancellationToken = default);
    }
}

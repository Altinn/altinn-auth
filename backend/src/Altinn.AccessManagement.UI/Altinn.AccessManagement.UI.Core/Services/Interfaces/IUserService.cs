using Altinn.AccessManagement.UI.Core.Models;
using Altinn.AccessManagement.UI.Core.Models.AccessManagement;
using Altinn.AccessManagement.UI.Core.Models.Common.Frontend;
using Altinn.AccessManagement.UI.Core.Models.Profile;
using Altinn.AccessManagement.UI.Core.Models.User;

namespace Altinn.AccessManagement.UI.Core.Services.Interfaces
{
    /// <summary>
    /// Service for delegations
    /// </summary>
    public interface IUserService
    {
        /// <summary>
        /// Gets the user's preferences from altinn profile
        /// </summary>
        /// <param name="userId">Id of user</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>users preferred settings</returns>
        Task<UserProfileFE> GetUserProfile(int userId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Updates the current user's profile settings in altinn profile
        /// </summary>
        /// <param name="shouldShowDeletedEntities">The new value of the field in the profile settings</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>users new profile preferences</returns>
        Task<ProfileSettingPreference> SetShowDeletedProfileSetting(bool shouldShowDeletedEntities, CancellationToken cancellationToken = default);

        /// <summary>
        /// Updates the current user's language preference in altinn profile
        /// </summary>
        /// <param name="languageCode">Frontend standard language code (e.g. "no_nb", "no_nn", "en")</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task SetLanguageProfileSetting(string languageCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets a Party based on partyUuid if the party is in the users reporteelist
        /// </summary>
        /// <param name="partyUuid">The party UUID of the party to retrieve</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Party that corresponds to partyUuid parameter if it's in the users reporteelist</returns>
        Task<AuthorizedPartyFE> GetPartyFromReporteeListIfExists(Guid partyUuid, CancellationToken cancellationToken = default);

        /// <summary>
        /// Endpoint for reportees the authenticated user can act on behalf of
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of reportees</returns>
        Task<List<AuthorizedParty>> GetReporteeListForUser(CancellationToken cancellationToken = default);

        /// <summary>
        /// Function for getting the favorite actors of the authenticated user
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of partyUuids</returns>
        Task<List<string>> GetFavoriteActorUuids(CancellationToken cancellationToken = default);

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

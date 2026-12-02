using Altinn.AccessManagement.UI.Core.ClientInterfaces;
using Altinn.AccessManagement.UI.Core.Helpers;
using Altinn.AccessManagement.UI.Core.Models;
using Altinn.AccessManagement.UI.Core.Models.AccessManagement;
using Altinn.AccessManagement.UI.Core.Models.Common.Frontend;
using Altinn.AccessManagement.UI.Core.Models.Profile;
using Altinn.AccessManagement.UI.Core.Models.User;
using Altinn.AccessManagement.UI.Core.Services.Interfaces;

namespace Altinn.AccessManagement.UI.Core.Services
{
    /// <summary>
    /// Service that integrates with the delegation client. Processes and maps the required data to the frontend model
    /// </summary>
    public class UserService : IUserService
    {
        private readonly IProfileClient _profileClient;
        private readonly IAccessManagementClientV0 _accessManagementClientV0;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserService"/> class.
        /// </summary>
        /// <param name="profileClient">handler for profile client</param>
        /// <param name="accessManagementClientV0">handler for old AM client</param>
        public UserService(
            IProfileClient profileClient,
            IAccessManagementClientV0 accessManagementClientV0)
        {
            _profileClient = profileClient;
            _accessManagementClientV0 = accessManagementClientV0;
        }

        /// <inheritdoc/>
        public async Task<UserProfileFE> GetUserProfile(int userId, CancellationToken cancellationToken = default)
        {
            UserProfile userProfile = await _profileClient.GetUserProfile(userId, cancellationToken);
            return userProfile == null ? null : new UserProfileFE(userProfile);
        }

        /// <inheritdoc/>
        public async Task<ProfileSettingPreference> SetShowDeletedProfileSetting(bool shouldShowDeletedEntities, CancellationToken cancellationToken = default)
        {
            ProfileSettingPreference change = new ProfileSettingPreference
            {
                ShouldShowDeletedEntities = shouldShowDeletedEntities
            };
            return await _profileClient.PatchCurrentUserProfileSetting(change, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task SetLanguageProfileSetting(string languageCode, CancellationToken cancellationToken = default)
        {
            string backendLanguage = LanguageHelper.GetBackendStandardLanguage(languageCode);
            if (string.IsNullOrEmpty(backendLanguage))
            {
                throw new ArgumentException($"Unsupported language code: {languageCode}", nameof(languageCode));
            }

            ProfileSettingPreference change = new ProfileSettingPreference { Language = backendLanguage };
            await _profileClient.PatchCurrentUserProfileSetting(change, cancellationToken);
        }

        /// <inheritdoc/>        
        public async Task<AuthorizedPartyFE> GetPartyFromReporteeListIfExists(Guid partyUuid, CancellationToken cancellationToken = default)
        {
            AuthorizedParty partyInfo = await _accessManagementClientV0.GetPartyFromReporteeListIfExists(partyUuid, cancellationToken);
            return AuthorizedPartyFE.FromAuthorizedParty(partyInfo);
        }

        /// <inheritdoc/>        
        public async Task<List<AuthorizedParty>> GetReporteeListForUser(CancellationToken cancellationToken = default)
        {
            List<AuthorizedParty> parties = await _accessManagementClientV0.GetReporteeListForUser(cancellationToken);
            return parties;
        }

        /// <inheritdoc/>
        public async Task<List<string>> GetFavoriteActorUuids(CancellationToken cancellationToken = default)
        {
            ProfileGroup favoriteProfileGroup = await _profileClient.GetFavoriteProfileGroup(cancellationToken);
            return favoriteProfileGroup?.Parties;
        }

        /// <inheritdoc/>
        public async Task AddPartyUuidToFavorites(Guid partyUuid, CancellationToken cancellationToken = default)
        {
            await _profileClient.AddPartyUuidToFavorites(partyUuid, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task DeletePartyUuidFromFavorites(Guid partyUuid, CancellationToken cancellationToken = default)
        {
            await _profileClient.DeletePartyUuidFromFavorites(partyUuid, cancellationToken);
        }
    }
}

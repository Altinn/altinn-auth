namespace Altinn.AMUI.Core.Configuration
{
    /// <summary>
    /// Feature flag names for use in turning features off and on in different envs.
    /// Flag values are read through <see cref="Microsoft.FeatureManagement.IFeatureManager" />, sourced from
    /// Azure App Configuration in deployed environments and from the FeatureManagement
    /// section in appsettings when running locally.
    /// </summary>
    public static class FeatureFlags
    {
        /// <summary>
        /// Whether or not to show handled sent and received access package and resource requests
        /// </summary>
        public const string ShowHandledRequests = "AccessManagementUI.ShowHandledRequests";

        /// <summary>
        /// Whether or not to include ID-porten authorizations in active consents list
        /// </summary>
        public const string ShowIdPortenAuthorizations = "AccessManagementUI.ShowIdPortenAuthorizations";

        /// <summary>
        /// Whether or not to show the planned maintenance service announcement on the settings page
        /// </summary>
        public const string ShowSettingsPageServiceAnnouncement = "AccessManagementUI.ShowSettingsPageServiceAnnouncement";

        /// <summary>
        /// Whether or not to replace the content of the role tabs with an alert saying that Altinn 2 roles have been removed
        /// </summary>
        public const string ShowRolesRemovedAlert = "AccessManagementUI.ShowRolesRemovedAlert";

        /// <summary>
        /// Whether or not to show an alert banner at the top of the page
        /// </summary>
        public const string ShowAlertTopBanner = "AccessManagementUI.ShowAlertTopBanner";

        /// <summary>
        /// Whether or not to enable bankruptcy estate administration features
        /// </summary>
        public const string EnableBankruptcyEstateAdministration = "AccessManagementUI.EnableBankruptcyEstateAdministration";

        /// <summary>
        /// Whether or not to let users choose which rights to request for a resource
        /// </summary>
        public const string EnableRequestRightKeys = "AccessManagementUI.EnableRequestRightKeys";

        /// <summary>
        /// Whether or not to show system users as users in Users, Poa overview and client administration lists.
        /// </summary>
        public const string ShowSystemUsersAsRightHolders = "AccessManagementUI.ShowSystemUsersAsRightHolders";

        /// <summary>
        /// Whether or not to enable bankruptcy estate administration features
        /// </summary>
        public const string EnableBankruptcyEstateAdministration = "AccessManagementUI.EnableBankruptcyEstateAdministration";
    }
}

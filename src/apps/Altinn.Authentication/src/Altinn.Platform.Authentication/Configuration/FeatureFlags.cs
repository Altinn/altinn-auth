namespace Altinn.Platform.Authentication.Configuration
{
    /// <summary>
    /// Feature flags 
    /// </summary>
    public static class FeatureFlags
    {
        /// <summary>
        /// audit log flag
        /// </summary>
        public const string AuditLog = "AuditLog";

        /// <summary>
        /// Feature flag for SystemUser Controller and functionality
        /// </summary>
        public const string SystemUser = "SystemUser";

        /// <summary>
        /// Feature flag for version 2 of the vendor API for system user requests (#5228).
        /// When it is off, the v2 routes answer 404.
        /// </summary>
        public const string SystemUserRequestV2 = "SystemUserRequestV2";

        /// <summary>
        /// Feature flag for supporting ID token exchange for self-registered email users.
        /// </summary>
        public const string SupportIDTokenExchangeForSelfRegisteredEmailUsers = "SupportIDTokenExchangeForSelfRegisteredEmailUsers";
    }
}

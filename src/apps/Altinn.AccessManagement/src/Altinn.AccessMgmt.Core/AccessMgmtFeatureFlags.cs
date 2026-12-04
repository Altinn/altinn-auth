namespace Altinn.AccessMgmt.Core;

/// <summary>
/// Feature flags for Access Management
/// </summary>
public static class AccessMgmtFeatureFlags
{
    /// <summary>
    /// Specifies if the register data should be streamed from register service to access management database
    /// </summary>
    public const string HostedServicesRegisterSync = $"AccessMgmt.Core.HostedServices.RegisterSync";

    /// <summary>
    /// Specifies if the register data should be streamed from register service to access management database
    /// </summary>
    public const string HostedServicesRegisterSyncImport = $"AccessMgmt.Core.HostedServices.RegisterSync.Import";

    /// <summary>
    /// Specifies if the resource registry data should be streamed from resource registry service to access management database
    /// </summary>
    public const string HostedServicesResourceRegistrySync = $"AccessMgmt.Core.HostedServices.ResourceRegistrySync";

    /// <summary>
    /// Specifies if the resource registry sync should read resource metadata from the resource change feed
    /// (<c>resource/changes</c>) before syncing subject relations from <c>resource/updated</c>. Subject relations
    /// are then only linked to resources the change feed has synced, instead of fetching each resource again.
    /// Requires <see cref="HostedServicesResourceRegistrySync"/>, and a resource registry where every page of the
    /// change feed with items has a next link.
    /// </summary>
    public const string HostedServicesResourceRegistrySyncChangeFeed = $"AccessMgmt.Core.HostedServices.ResourceRegistrySync.ChangeFeed";

    /// <summary>
    /// Represents the handler for proessing pending outbox messages.
    /// </summary>
    public const string HostedServicesOutboxHandler = $"AccessMgmt.Core.HostedServices.Outbox.Handler";

    /// <summary>
    /// Represents the handler for outbox messages that couldn't be processed.
    /// </summary>
    public const string HostedServicesOutboxReaper = $"AccessMgmt.Core.HostedServices.Outbox.Reaper";

    #region Outbox

    /// <summary>
    /// Specifies if notifications for pending requests are enabled.
    /// </summary>
    public const string OutboxRequestPendingNotify = $"AccessMgmt.Core.Outbox.RequestPendingNotify";

    /// <summary>
    /// Specifies if notifications for approved requests are enabled.
    /// </summary>
    public const string OutboxRequestReviewedNotify = $"AccessMgmt.Core.Outbox.RequestReviewedNotify";

    /// <summary>
    /// Specifies if notifications should be sent if rightholder assignemnt is added.
    /// </summary>
    public const string OutboxRightholderAddedNotify = $"AccessMgmt.Core.Outbox.RightholderAddedNotify";

    /// <summary>
    /// Specifies if notifications should be sent if rightholder assignemnt is removed.
    /// </summary>
    public const string OutboxRightholderRemovedNotify = $"AccessMgmt.Core.Outbox.RightholderRemovedNotify";

    /// <summary>
    /// Specifies if notifications should be sent if package is added.
    /// </summary>
    public const string OutboxAccessAddedNotify = $"AccessMgmt.Core.Outbox.AccessAddedNotify";

    /// <summary>
    /// Specifies if notifications should be sent if package is removed.
    /// </summary>
    public const string OutboxAccessRemovedNotify = $"AccessMgmt.Core.Outbox.AccessRemovedNotify";

    /// <summary>
    /// Specifies if notifications should be sent if aggent is added.
    /// </summary>
    public const string OutboxAgentAddedNotify = $"AccessMgmt.Core.Outbox.AgentAddedNotify";

    /// <summary>
    /// Specifies if notifications should be sent if agent is removed.
    /// </summary>
    public const string OutboxAgentRemovedNotify = $"AccessMgmt.Core.Outbox.AgentRemovedNotify";

    /// <summary>
    /// Specifies if notifications should be sent if client is added.
    /// </summary>
    public const string OutboxClientAddedNotify = $"AccessMgmt.Core.Outbox.ClientAddedNotify";

    /// <summary>
    /// Specifies if notifications should be sent if client is removed.
    /// </summary>
    public const string OutboxClientRemovedNotify = $"AccessMgmt.Core.Outbox.ClientRemovedNotify";

    /// <summary>
    /// Specifies if notifications should be sent if instance is added.
    /// </summary>
    public const string OutboxInstanceAddedNotify = $"AccessMgmt.Core.Outbox.InstanceAddedNotify";

    /// <summary>
    /// Specifies if notifications should be sent if instance is removed.
    /// </summary>
    public const string OutboxInstanceRemovedNotify = $"AccessMgmt.Core.Outbox.InstanceRemovedNotify";

    #endregion

    /// <summary>
    /// Enables the Maskinporten admin API endpoints (consumers and suppliers) in the enduser API.
    /// </summary>
    public const string EnableEnduserMaskinportenAdminApi = "AccessManagement.Enduser.MaskinportenAdminApi";

    /// <summary>
    /// Enables request assignment resource endpoints in enduser and serviceowner APIs.
    /// </summary>
    public const string EnableRequestAssignmentResource = "AccessMgmt.Controller.RequestAssignment.Resource";

    /// <summary>
    /// Enables request assignment package endpoints in enduser and serviceowner APIs.
    /// </summary>
    public const string EnableRequestAssignmentPackage = "AccessMgmt.Controller.RequestAssignment.Package";

    /// <summary>
    /// Enables system users (from-party) to send access requests to organizations. Trial feature;
    /// access to the endpoint is granted by the <c>altinn:accessmanagement/systemuser:requests.write</c> Maskinporten scope.
    /// </summary>
    public const string EnableSystemUserRequests = "AccessMgmt.Controller.RequestAssignment.SystemUserRequests";

    /// <summary>
    /// Enables the resource delegation endpoints in the serviceowner connections API.
    /// </summary>
    public const string EnableServiceOwnerResourceDelegation = "AccessMgmt.Controller.ServiceOwner.ResourceDelegation";

    /// <summary>
    /// Represents the configuration key used to disable cache invalidation for Altinn 2 cache.
    /// </summary>
    /// <remarks>Set this key in the application's configuration to prevent automatic invalidation of the
    /// Altinn 2 cache. To prevent errors when the endpoint no longer responds after Altinn 2 is decommissioned, 
    /// this flag should be enabled before the decommissioning date and remain enabled until the endpoint is removed from the codebase.
    /// </remarks>
    public const string DisableAltinn2CacheInvalidation = "AccessManagement.Altinn2CacheInvalidation.Disable";

    /// <summary>
    /// Feature flag for including v2 client-delegated resources in PIP GetAllDelegationChanges response.
    /// </summary>
    public const string IncludeClientDelegatedResourcesInPip = "AccessManagement.Pip.IncludeClientDelegatedResources";

    /// <summary>
    /// Feature flag for including client-delegated resources in ConnectionQuery and AuthorizedParties response.
    /// </summary>
    public const string IncludeClientDelegationResourcesInConnectionQuery = "AccessManagement.ConnectionQuery.IncludeClientDelegationResources";

    /// <summary>
    /// Enables ADOS (administrative unit - public sector) entities to be treated as subunits that inherit
    /// all mainunit access, equal to BEDR/AAFY. Gates both the write side (setting <c>Entity.ParentId</c>
    /// during CCR role sync) and the read side (consuming <c>ParentId</c> for ADOS entities in ConnectionQuery),
    /// so the behavior is fully reversible without clearing stored parent references.
    /// </summary>
    public const string AdosSubunitInheritance = "AccessManagement.Subunit.AdosInheritance";

    /// <summary>
    /// Excludes all Altinn 2 roles (roles provided by <c>ProviderConstants.Altinn2</c>) from connections,
    /// authorized parties, the policy information point and resource delegation checks.
    /// Read-side only; stored assignments are kept, so the behavior is fully reversible.
    /// </summary>
    public const string DisableAltinn2Roles = "AccessManagement.Roles.DisableAltinn2";

    /// <summary>
    /// Enables the activity log endpoints under enduser/connections (assignment and
    /// delegation events).
    /// </summary>
    public const string EnableEnduserConnectionsActivityLogApi = "AccessManagement.Enduser.ConnectionsActivityLogApi";

    /// <summary>
    /// Enables the activity log endpoints under enduser/request (access request events).
    /// </summary>
    public const string EnableEnduserRequestActivityLogApi = "AccessManagement.Enduser.RequestActivityLogApi";

    /// <summary>
    /// Enables the v2 request endpoints under enduser/request, where resource requests
    /// can name the rights (right keys) being requested.
    /// </summary>
    public const string EnableEnduserRequestV2Api = "AccessManagement.Enduser.RequestV2Api";

    /// <summary>
    /// Enables the activity log endpoints under enduser/maskinporten (Maskinporten schema
    /// delegation events — the Supplier-role slice of the log).
    /// </summary>
    public const string EnableEnduserMaskinportenActivityLogApi = "AccessManagement.Enduser.MaskinportenActivityLogApi";

    /// <summary>
    /// Applies the <c>includeSubParties</c> and <c>includeInactiveParties</c> filters in AuthorizedParties.
    /// When disabled, both filters are treated as <c>true</c> and every subunit and deleted party is returned,
    /// which is the behaviour from before the filters were implemented. Gates the Enduser default (<c>auto</c>),
    /// where the user's profile settings start to decide the result.
    /// </summary>
    public const string AuthorizedPartiesSubAndInactivePartiesFilters = "AccessManagement.AuthorizedParties.SubAndInactivePartiesFilters";

    /// <summary>
    /// Includes who last changed each access and when (<c>auditInfo</c> on permissions) in the
    /// enduser connections endpoints for access packages, resources and instances. Reading the audit columns turns
    /// index-only scans into index scans with heap lookups, so turning the flag off removes that extra load at runtime;
    /// <c>auditInfo</c> is then <c>null</c>.
    /// </summary>
    public const string EnableEnduserConnectionsChangeInfo = "AccessManagement.Enduser.ConnectionsChangeInfo";

    /// <summary>
    /// Checks the scope in a service owner's lookup on <c>maskinporten/delegations</c> against the prefixes
    /// the organization owns in Samarbeidsportalen, instead of the <c>consumer_prefix</c> claims in the token.
    /// </summary>
    public const string MaskinportenValidateScopePrefixWithApi = "AccessManagement.Maskinporten.ValidateScopePrefixWithApi";
}

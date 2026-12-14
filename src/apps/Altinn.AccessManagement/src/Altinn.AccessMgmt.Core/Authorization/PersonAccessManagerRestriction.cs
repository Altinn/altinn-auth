namespace Altinn.AccessMgmt.Core.Authorization;

/// <summary>
/// The direction a <see cref="PersonAccessManagerRequirement"/> denies an access manager for a person.
/// An access manager for a person administers the access the person gives to others, so what
/// is denied is always access the person receives, or asks to receive.
/// </summary>
public enum PersonAccessManagerRestriction
{
    /// <summary>
    /// Connections the person has received (from-others): <c>direction=to</c> when the request
    /// carries a direction parameter, as on the connections activity log, otherwise <c>to</c> equal to <c>party</c>.
    /// </summary>
    IncomingConnections = 0,

    /// <summary>
    /// Requests the person has sent, asking others for access. The route itself is about sent
    /// requests, so the restriction always applies; use it only on such routes.
    /// </summary>
    SentRequests = 1,

    /// <summary>
    /// The activity log of requests the person has sent (<c>direction=from</c>). Applies unless every
    /// <c>direction</c> value is <c>to</c>, so a missing, unknown or repeated direction is denied.
    /// </summary>
    SentRequestActivity = 2,
}

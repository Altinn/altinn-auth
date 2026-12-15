using Altinn.Authorization.Enums;

namespace Altinn.Authorization.Extensions;

/// <summary>
/// Extension methods for <see cref="AccessRestriction"/>.
/// </summary>
public static class AccessRestrictionExtensions
{
    /// <summary>
    /// Gets a value indicating whether the access restriction only considers access received through a via-party organization,
    /// and therefore requires the <c>urn:altinn:via-party:organization:identifier-no</c> attribute.
    /// Access that can't be scoped by via-party, such as OED roles, must not be considered in these modes.
    /// </summary>
    public static bool RequiresViaParty(this AccessRestriction accessRestriction) =>
        accessRestriction is AccessRestriction.ClientDelegation or AccessRestriction.ClientDelegationAndKeyRole;
}

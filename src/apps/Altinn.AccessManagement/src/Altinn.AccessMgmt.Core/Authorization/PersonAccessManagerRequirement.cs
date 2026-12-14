using Microsoft.AspNetCore.Authorization;

namespace Altinn.AccessMgmt.Core.Authorization;

/// <summary>
/// Authorization requirement that restricts an access manager for a person to the access
/// the person gives to others. When the authenticated user is not the party and the party
/// is a person, the direction given by <see cref="Restriction"/> is denied. The person
/// themselves and access managers for organizations are not restricted.
/// </summary>
public sealed class PersonAccessManagerRequirement : IAuthorizationRequirement
{
    /// <summary>
    /// Restricts the "from-others" direction (incoming connections) in the Connections API.
    /// </summary>
    public PersonAccessManagerRequirement()
        : this(PersonAccessManagerRestriction.IncomingConnections)
    {
    }

    /// <summary>
    /// Restricts the given direction.
    /// </summary>
    /// <param name="restriction">The direction to deny an access manager for a person.</param>
    public PersonAccessManagerRequirement(PersonAccessManagerRestriction restriction)
    {
        Restriction = restriction;
    }

    /// <summary>
    /// Gets the direction denied to an access manager for a person.
    /// </summary>
    public PersonAccessManagerRestriction Restriction { get; }
}

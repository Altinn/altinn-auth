using Altinn.AccessMgmt.Core.Services.Contracts;
using Altinn.AccessMgmt.PersistenceEF.Constants;

namespace Altinn.AccessMgmt.Core.Authorization;

/// <summary>
/// The core of the person access-manager rule, shared by <see cref="PersonAccessManagerHandler"/>
/// and the endpoints that only learn the direction from the stored record, such as reading a
/// single request: an access manager for a person administers the access that person gives to
/// others, not the access the person receives or asks to receive.
/// </summary>
public static class PersonAccessManagerRule
{
    /// <summary>
    /// Whether the user acts for another party that is a person, and so is restricted to the
    /// access that person gives to others. The person themselves and access managers for
    /// organizations are not restricted. A party that cannot be found is treated as restricted,
    /// so the rule fails closed.
    /// </summary>
    /// <param name="entityService">Looks up the party's entity type.</param>
    /// <param name="userPartyUuid">The authenticated user's party uuid, or <see cref="Guid.Empty"/> when unknown.</param>
    /// <param name="party">The party the user acts for.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public static async Task<bool> IsActingForAnotherPerson(IEntityService entityService, Guid userPartyUuid, Guid party, CancellationToken cancellationToken)
    {
        if (userPartyUuid == party)
        {
            return false;
        }

        var entity = await entityService.GetEntity(party, cancellationToken);
        return entity is null || entity.TypeId == EntityTypeConstants.Person.Id;
    }
}

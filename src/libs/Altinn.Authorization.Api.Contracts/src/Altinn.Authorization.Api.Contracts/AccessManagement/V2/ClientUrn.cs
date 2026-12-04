using Altinn.Authorization.Api.Contracts.Register;
using Altinn.Urn;

namespace Altinn.Authorization.Api.Contracts.AccessManagement.V2;

/// <summary>
/// A reference to a client in the form of an URN: a party uuid, an organization number or a
/// person identifier.
/// </summary>
[KeyValueUrn]
public abstract partial record ClientUrn
{
    /// <summary>
    /// Try to get the urn as a party uuid.
    /// </summary>
    /// <param name="partyUuid">The resulting party uuid.</param>
    /// <returns><see langword="true"/> if this client reference is a party uuid, otherwise <see langword="false"/>.</returns>
    [UrnKey("altinn:party:uuid", Canonical = true)]
    public partial bool IsPartyUuid(out Guid partyUuid);

    /// <summary>
    /// Try to get the urn as an organization number.
    /// </summary>
    /// <param name="organizationIdentifier">The resulting organization number.</param>
    /// <returns><see langword="true"/> if this client reference is an organization number, otherwise <see langword="false"/>.</returns>
    [UrnKey("altinn:organization:identifier-no", Canonical = true)]
    public partial bool IsOrganizationId(out OrganizationNumber organizationIdentifier);

    /// <summary>
    /// Try to get the urn as a person identifier.
    /// </summary>
    /// <param name="personIdentifier">The resulting person identifier.</param>
    /// <returns><see langword="true"/> if this client reference is a person identifier, otherwise <see langword="false"/>.</returns>
    [UrnKey("altinn:person:identifier-no", Canonical = true)]
    public partial bool IsPersonId(out PersonIdentifier personIdentifier);
}

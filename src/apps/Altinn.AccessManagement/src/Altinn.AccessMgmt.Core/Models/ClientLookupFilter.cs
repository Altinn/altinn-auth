using System.Diagnostics.CodeAnalysis;
using Altinn.AccessManagement.Core.Errors;
using Altinn.Authorization.ProblemDetails;
using ContractsV2 = Altinn.Authorization.Api.Contracts.AccessManagement.V2;

namespace Altinn.AccessMgmt.Core.Models;

/// <summary>
/// The client identifiers of a client lookup, parsed and grouped by identifier type. A client
/// passes the filter when it matches any of the identifiers.
/// </summary>
/// <param name="PartyUuids">Party uuids of the clients to look up.</param>
/// <param name="OrganizationIdentifiers">Organization numbers of the clients to look up.</param>
/// <param name="PersonIdentifiers">Person identifiers of the clients to look up.</param>
public sealed record ClientLookupFilter(
    IReadOnlyList<Guid> PartyUuids,
    IReadOnlyList<string> OrganizationIdentifiers,
    IReadOnlyList<string> PersonIdentifiers)
{
    /// <summary>
    /// Parses the client URNs of a lookup request. Validation errors point at the position of the
    /// value and never repeat the value itself, since it can be a person identifier.
    /// </summary>
    /// <param name="clients">The client URNs from the request.</param>
    /// <param name="errors">Receives a validation error for each invalid value.</param>
    /// <param name="filter">The parsed filter when every value is valid.</param>
    /// <returns><see langword="true"/> when the list is valid, otherwise <see langword="false"/>.</returns>
    public static bool TryCreate(IReadOnlyList<string?>? clients, ref ValidationProblemBuilder errors, [NotNullWhen(true)] out ClientLookupFilter? filter)
    {
        filter = null;

        if (clients is null || clients.Count == 0)
        {
            errors.Add(ValidationErrors.EmptyList, "/clients", [new("clients", "At least one client is required.")]);
            return false;
        }

        if (clients.Count > ContractsV2.ClientLookupInputDto.MaxClients)
        {
            errors.Add(ValidationErrors.TooManyValues, "/clients", [new("clients", $"At most {ContractsV2.ClientLookupInputDto.MaxClients} values are allowed.")]);
            return false;
        }

        var partyUuids = new HashSet<Guid>();
        var organizationIdentifiers = new HashSet<string>();
        var personIdentifiers = new HashSet<string>();
        var valid = true;

        for (var i = 0; i < clients.Count; i++)
        {
            if (!ContractsV2.ClientUrn.TryParse(clients[i], out var urn))
            {
                errors.Add(
                    ValidationErrors.InvalidPartyUrn,
                    $"/clients[{i}]",
                    [new("clients", "Must be a valid urn:altinn:party:uuid, urn:altinn:organization:identifier-no or urn:altinn:person:identifier-no.")]);
                valid = false;
            }
            else if (urn.IsPartyUuid(out var partyUuid))
            {
                partyUuids.Add(partyUuid);
            }
            else if (urn.IsOrganizationId(out var organizationIdentifier))
            {
                organizationIdentifiers.Add(organizationIdentifier.ToString());
            }
            else if (urn.IsPersonId(out var personIdentifier))
            {
                personIdentifiers.Add(personIdentifier.ToString());
            }
        }

        if (!valid)
        {
            return false;
        }

        filter = new ClientLookupFilter([.. partyUuids], [.. organizationIdentifiers], [.. personIdentifiers]);
        return true;
    }
}

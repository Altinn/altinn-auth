using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Altinn.Platform.Authentication.Core.Models.Rights.ConnectionsDtos;

/// <summary>
/// Request body for Access Management's
/// <c>POST v2/enduser/clientdelegations/clients/lookup</c>, which returns only the
/// facilitator's clients that match <see cref="Clients"/>.
/// </summary>
/// <remarks>
/// <see cref="Clients"/> is always OR. <c>match</c> is not sent, so Access Management uses its
/// default <c>Any</c> for <see cref="Packages"/>: a client is returned when it holds at least one
/// of the packages.
/// </remarks>
[ExcludeFromCodeCoverage]
public class ClientLookupInputDto
{
    /// <summary>
    /// Client identifiers as URNs, e.g. <c>urn:altinn:party:uuid:{uuid}</c>.
    /// </summary>
    [JsonPropertyName("clients")]
    public List<string> Clients { get; set; } = [];

    /// <summary>
    /// Access package URNs to filter on. The response shows only the matched packages.
    /// </summary>
    [JsonPropertyName("packages")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Packages { get; set; }
}

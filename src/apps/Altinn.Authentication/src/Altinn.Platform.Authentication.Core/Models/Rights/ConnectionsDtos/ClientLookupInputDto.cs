using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Altinn.Platform.Authentication.Core.Models.Rights.ConnectionsDtos;

/// <summary>
/// Request body for <c>POST v2/enduser/clientdelegations/clients/lookup</c>.
/// </summary>
[ExcludeFromCodeCoverage]
public class ClientLookupInputDto
{
    /// <summary>
    /// Client URNs, e.g. <c>urn:altinn:party:uuid:{uuid}</c>.
    /// </summary>
    [JsonPropertyName("clients")]
    public List<string> Clients { get; set; } = [];

    /// <summary>
    /// Access package URNs to filter on.
    /// </summary>
    [JsonPropertyName("packages")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Packages { get; set; }
}

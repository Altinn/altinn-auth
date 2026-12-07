using System.Text.Json.Serialization;
using Altinn.Authorization.Api.Contracts.AccessManagement.Enums;

namespace Altinn.Authorization.Api.Contracts.AccessManagement.V2;

/// <summary>
/// Input for looking up specific clients of a party. The client identifiers are sent in the
/// request body, because a person identifier must not be part of a url.
/// </summary>
/// <remarks>
/// How the filters are combined:
/// <list type="bullet">
/// <item><see cref="Clients"/> is always matched with OR: a client is included when it matches any of the identifiers.</item>
/// <item><see cref="Match"/> applies only to <see cref="Roles"/>, <see cref="Packages"/> and <see cref="Resources"/>, never to <see cref="Clients"/>.</item>
/// <item>Different filters are always combined with AND: a client has to pass every filter that is set.</item>
/// </list>
/// </remarks>
public class ClientLookupInputDto
{
    /// <summary>
    /// The highest number of values allowed in <see cref="Clients"/>. Every value in the list
    /// counts, also when several values identify the same client.
    /// </summary>
    public const int MaxClients = 100;

    /// <summary>
    /// The highest number of values allowed in each of <see cref="Roles"/>, <see cref="Packages"/>
    /// and <see cref="Resources"/>.
    /// </summary>
    public const int MaxFilterValues = 100;

    /// <summary>
    /// The clients to look up, each as an URN: <c>urn:altinn:party:uuid:{uuid}</c>,
    /// <c>urn:altinn:organization:identifier-no:{organization number}</c> or
    /// <c>urn:altinn:person:identifier-no:{person identifier}</c>. Required, with between 1 and
    /// <see cref="MaxClients"/> values. A client is included when it matches any of the identifiers.
    /// An identifier that is unknown, or that is not a client of the party, matches nothing. A client
    /// that has not given the party any packages or resources is returned with empty access lists.
    /// </summary>
    [JsonPropertyName("clients")]
    public List<string> Clients { get; set; } = [];

    /// <summary>
    /// Optional role filter: code, urn or identifier of roles the client has assigned to the party.
    /// At most <see cref="MaxFilterValues"/> values.
    /// </summary>
    [JsonPropertyName("roles")]
    public List<string>? Roles { get; set; }

    /// <summary>
    /// Optional package filter: urns of access packages the client has given the party. When set,
    /// the response shows only the matched packages. At most <see cref="MaxFilterValues"/> values.
    /// </summary>
    [JsonPropertyName("packages")]
    public List<string>? Packages { get; set; }

    /// <summary>
    /// Optional resource filter: resource registry identifiers of resources the client has delegated
    /// to the party. When set, the response shows only the matched resources. At most
    /// <see cref="MaxFilterValues"/> values.
    /// </summary>
    [JsonPropertyName("resources")]
    public List<string>? Resources { get; set; }

    /// <summary>
    /// Whether a client has to hold any (default) or every value in each of <see cref="Roles"/>,
    /// <see cref="Packages"/> and <see cref="Resources"/>. It never applies to <see cref="Clients"/>.
    /// Allowed values are <c>any</c> and <c>all</c>; any other value is rejected.
    /// </summary>
    [JsonPropertyName("match")]
    public FilterMatch Match { get; set; } = FilterMatch.Any;
}

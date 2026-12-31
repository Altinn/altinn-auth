using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Altinn.Platform.Authentication.Core.Models.AccessPackages;

namespace Altinn.Platform.Authentication.Core.Models.SystemUsers.V2;

/// <summary>
/// An access set for clients: access packages and single rights that belong together.
/// The id of the set is the key in <c>clientAccessSets</c>.
/// </summary>
public class ClientAccessSetV2
{
    /// <summary>
    /// The name of the set in nb, nn and en. Provisional field name (#4633).
    /// </summary>
    [Required]
    [JsonPropertyName("name")]
    public required LocalizedNameV2 Name { get; set; }

    /// <summary>
    /// The access packages in the set.
    /// </summary>
    [JsonPropertyName("accessPackages")]
    public List<AccessPackage>? AccessPackages { get; set; }

    /// <summary>
    /// The single rights in the set.
    /// </summary>
    [JsonPropertyName("rights")]
    public List<ResourceRightV2>? Rights { get; set; }
}

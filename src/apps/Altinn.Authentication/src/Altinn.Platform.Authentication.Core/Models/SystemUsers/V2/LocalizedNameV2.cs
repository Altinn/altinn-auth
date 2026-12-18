using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Altinn.Platform.Authentication.Core.Models.SystemUsers.V2;

/// <summary>
/// A name in Bokmål, Nynorsk and English. All three are required.
/// </summary>
public class LocalizedNameV2
{
    /// <summary>
    /// The name in Bokmål.
    /// </summary>
    [Required]
    [JsonPropertyName("nb")]
    public required string Nb { get; set; }

    /// <summary>
    /// The name in Nynorsk.
    /// </summary>
    [Required]
    [JsonPropertyName("nn")]
    public required string Nn { get; set; }

    /// <summary>
    /// The name in English.
    /// </summary>
    [Required]
    [JsonPropertyName("en")]
    public required string En { get; set; }
}

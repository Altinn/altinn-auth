using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Altinn.Platform.Authentication.Core.Models.SystemUsers.V2;

/// <summary>
/// A single right in v2: one resource, given as <c>{ "resource": "&lt;resource id&gt;" }</c>.
/// </summary>
/// <remarks>
/// Form proposed in #4797. Not yet reflected in the model in #4633, which still shows the v1 form.
/// Being an object, it can get optional fields such as <c>actions</c> later without breaking clients.
/// </remarks>
public class ResourceRightV2
{
    /// <summary>
    /// The id of the resource in the Resource Registry.
    /// </summary>
    [Required]
    [JsonPropertyName("resource")]
    public required string Resource { get; set; }
}

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Altinn.Platform.Authentication.Core.Models.AccessPackages;

namespace Altinn.Platform.Authentication.Core.Models.SystemUsers.V2;

/// <summary>
/// Request body for <c>POST authentication/api/v2/systemuser/request/vendor</c>.
/// </summary>
/// <remarks>
/// The model follows "Samlet modell for forespørselen i versjon 2" in #4633, with rights in the
/// form proposed in #4797. Validation belongs to #4634 and storage to #4635.
/// </remarks>
public class CreateRequestSystemUserV2
{
    /// <summary>
    /// The id of the registered system. It must be owned by the vendor in the token.
    /// </summary>
    [Required]
    [JsonPropertyName("systemId")]
    public required string SystemId { get; set; }

    /// <summary>
    /// The organisation number of the customer.
    /// </summary>
    [Required]
    [JsonPropertyName("partyOrgNo")]
    public required string PartyOrgNo { get; set; }

    /// <summary>
    /// The vendor's own reference. Defaults to <see cref="PartyOrgNo"/> when left out.
    /// <c>systemId</c>, <c>partyOrgNo</c> and <c>externalRef</c> are unique together, across v1 and v2.
    /// </summary>
    [JsonPropertyName("externalRef")]
    public string? ExternalRef { get; set; }

    /// <summary>
    /// An optional display name for the system user.
    /// </summary>
    [JsonPropertyName("integrationTitle")]
    public string? IntegrationTitle { get; set; }

    /// <summary>
    /// <c>true</c>: the vendor decides the access. <c>false</c>: the customer decides, and the
    /// request has no access packages, rights or access sets. Required in v2.
    /// </summary>
    [Required]
    [JsonPropertyName("vendorLocked")]
    public bool? VendorLocked { get; set; }

    /// <summary>
    /// Access packages for the customer's own organisation. Only allowed with <c>vendorLocked: true</c>.
    /// </summary>
    [JsonPropertyName("accessPackages")]
    public List<AccessPackage>? AccessPackages { get; set; }

    /// <summary>
    /// Single rights for the customer's own organisation. Only allowed with <c>vendorLocked: true</c>.
    /// </summary>
    [JsonPropertyName("rights")]
    public List<ResourceRightV2>? Rights { get; set; }

    /// <summary>
    /// Access sets for clients, keyed by the set id. The order has no meaning.
    /// Only allowed with <c>vendorLocked: true</c>. Provisional field name (#4633).
    /// </summary>
    [JsonPropertyName("clientAccessSets")]
    public Dictionary<string, ClientAccessSetV2>? ClientAccessSets { get; set; }

    /// <summary>
    /// Optional redirect URL after the customer has approved or rejected the request.
    /// It must be registered on the system.
    /// </summary>
    [JsonPropertyName("redirectUrl")]
    public string? RedirectUrl { get; set; }
}

using System.Text.Json.Serialization;
using Altinn.Platform.Authentication.Core.Models.AccessPackages;

namespace Altinn.Platform.Authentication.Core.Models.SystemUsers.V2;

/// <summary>
/// A system user request as the vendor sees it in v2. It has the fields of the v1 response,
/// and the new fields as the vendor sent them.
/// </summary>
public class RequestSystemResponseV2
{
    /// <summary>
    /// The id of the request.
    /// </summary>
    [JsonPropertyName("id")]
    public Guid Id { get; set; }

    /// <summary>
    /// The id of the registered system.
    /// </summary>
    [JsonPropertyName("systemId")]
    public required string SystemId { get; set; }

    /// <summary>
    /// The organisation number of the customer.
    /// </summary>
    [JsonPropertyName("partyOrgNo")]
    public required string PartyOrgNo { get; set; }

    /// <summary>
    /// The vendor's own reference.
    /// </summary>
    [JsonPropertyName("externalRef")]
    public string? ExternalRef { get; set; }

    /// <summary>
    /// The display name for the system user.
    /// </summary>
    [JsonPropertyName("integrationTitle")]
    public string? IntegrationTitle { get; set; }

    /// <summary>
    /// Whether the vendor decides the access.
    /// </summary>
    [JsonPropertyName("vendorLocked")]
    public bool VendorLocked { get; set; }

    /// <summary>
    /// Access packages for the customer's own organisation. Always empty with <c>vendorLocked: false</c>.
    /// </summary>
    [JsonPropertyName("accessPackages")]
    public List<AccessPackage> AccessPackages { get; set; } = [];

    /// <summary>
    /// Single rights for the customer's own organisation. Always empty with <c>vendorLocked: false</c>.
    /// </summary>
    [JsonPropertyName("rights")]
    public List<ResourceRightV2> Rights { get; set; } = [];

    /// <summary>
    /// Access sets for clients, keyed by the set id, without order. Always empty with <c>vendorLocked: false</c>.
    /// </summary>
    [JsonPropertyName("clientAccessSets")]
    public Dictionary<string, ClientAccessSetV2> ClientAccessSets { get; set; } = [];

    /// <summary>
    /// The status of the request, as in v1.
    /// </summary>
    [JsonPropertyName("status")]
    public required string Status { get; set; }

    /// <summary>
    /// The redirect URL the vendor sent.
    /// </summary>
    [JsonPropertyName("redirectUrl")]
    public string? RedirectUrl { get; set; }

    /// <summary>
    /// The URL the vendor sends the customer to, to approve the request.
    /// </summary>
    [JsonPropertyName("confirmUrl")]
    public string? ConfirmUrl { get; set; }

    /// <summary>
    /// Whether the request has been escalated.
    /// </summary>
    [JsonPropertyName("escalated")]
    public bool Escalated { get; set; }

    /// <summary>
    /// When the request was created.
    /// </summary>
    [JsonPropertyName("created")]
    public DateTime Created { get; set; }
}

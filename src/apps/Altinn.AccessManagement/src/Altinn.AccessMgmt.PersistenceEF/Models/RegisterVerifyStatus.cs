namespace Altinn.AccessMgmt.PersistenceEF.Models;

/// <summary>
/// Per-organization result of the FFB job that verifies the role assignments imported from
/// Register: one row per organization, overwritten by every check.
/// </summary>
/// <remarks>
/// Written by the FFB admin tool only. The two automatic checks compare the organization's
/// assignment history with the Register event history, and its current assignments with the
/// Central Coordinating Register (Enhetsregisteret). A person can confirm the result manually.
/// </remarks>
public class RegisterVerifyStatus
{
    /// <summary>
    /// The organization entity.
    /// </summary>
    public Guid EntityId { get; set; }

    /// <summary>
    /// The organization number, for lookups and display.
    /// </summary>
    public string OrgNo { get; set; } = string.Empty;

    /// <summary>
    /// When the organization was last checked, by either check.
    /// </summary>
    public DateTimeOffset CheckedAt { get; set; }

    /// <summary>
    /// Whether the assignment history matches the Register event history; null when not checked.
    /// </summary>
    public bool? RegisterOk { get; set; }

    /// <summary>
    /// When the Register check last ran.
    /// </summary>
    public DateTimeOffset? RegisterCheckedAt { get; set; }

    /// <summary>
    /// What the Register check found, when it found something.
    /// </summary>
    public string? RegisterDetails { get; set; }

    /// <summary>
    /// Whether the current assignments match Enhetsregisteret; null when not checked.
    /// </summary>
    public bool? BrregOk { get; set; }

    /// <summary>
    /// When the Enhetsregisteret check last ran.
    /// </summary>
    public DateTimeOffset? BrregCheckedAt { get; set; }

    /// <summary>
    /// What the Enhetsregisteret check found, when it found something.
    /// </summary>
    public string? BrregDetails { get; set; }

    /// <summary>
    /// Whether a person has verified the organization manually.
    /// </summary>
    public bool ManuallyVerified { get; set; }

    /// <summary>
    /// When the organization was verified manually.
    /// </summary>
    public DateTimeOffset? ManuallyVerifiedAt { get; set; }

    /// <summary>
    /// Who verified the organization manually.
    /// </summary>
    public string? ManuallyVerifiedBy { get; set; }

    /// <summary>
    /// Comment from the manual verification.
    /// </summary>
    public string? ManualComment { get; set; }
}

namespace Altinn.AccessMgmt.PersistenceEF.Models;

/// <summary>
/// Suspicious behaviour found by the FFB job that verifies the role assignments imported from
/// Register, such as two managing directors at once or an assignment that disappears soon after
/// it was added.
/// </summary>
/// <remarks>
/// A finding is registered once: (<see cref="EntityId"/>, <see cref="Type"/>, <see cref="Key"/>)
/// is unique, so the next run does not report the same thing again.
/// </remarks>
public class RegisterVerifyFinding
{
    /// <summary>
    /// The finding id.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The organization entity.
    /// </summary>
    public Guid EntityId { get; set; }

    /// <summary>
    /// The organization number, for lookups and display.
    /// </summary>
    public string OrgNo { get; set; } = string.Empty;

    /// <summary>
    /// The kind of finding, e.g. <c>multiple_single_roles</c> or <c>role_blips_24</c>.
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Identifies the finding within the organization and type, so it is registered once.
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable description of what was found.
    /// </summary>
    public string Details { get; set; } = string.Empty;

    /// <summary>
    /// When the finding was registered.
    /// </summary>
    public DateTimeOffset RegisteredAt { get; set; }

    /// <summary>
    /// When a person looked at the finding.
    /// </summary>
    public DateTimeOffset? VerifiedAt { get; set; }

    /// <summary>
    /// Who looked at the finding.
    /// </summary>
    public string? VerifiedBy { get; set; }

    /// <summary>
    /// Comment from the person who looked at the finding.
    /// </summary>
    public string? VerifiedComment { get; set; }
}

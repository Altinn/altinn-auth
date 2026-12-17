namespace Altinn.AccessMgmt.FFB.Jobs;

/// <summary>
/// An organization to verify.
/// </summary>
public sealed record VerifyOrg(Guid Id, string OrgNo, string? Name);

/// <summary>
/// The parts of an entity the verification shows and matches on.
/// </summary>
public sealed record VerifyEntity(Guid Id, string? Name, string? OrgNo, DateOnly? DateOfBirth);

/// <summary>
/// One assignment being created or deleted in Access Management, rebuilt from the live and
/// history tables. <see cref="BySystem"/> is the system that made the change.
/// </summary>
public sealed record AmRoleEvent(Guid AssignmentId, Guid FromId, Guid ToId, Guid RoleId, bool Added, DateTimeOffset At, Guid? BySystem);

/// <summary>
/// One row of <c>register.external_role_assignment_event</c>. <see cref="Id"/> gives the order;
/// <see cref="At"/> is read from the UUID v7 <see cref="CmdId"/>.
/// </summary>
public sealed record RegisterRoleEvent(long Id, Guid FromId, Guid ToId, string Identifier, bool Added, Guid CmdId)
{
    /// <summary>
    /// When the command was created, or null when the command id is not a UUID v7.
    /// </summary>
    public DateTimeOffset? At => RegisterVerifyCheck.CommandTime(CmdId);
}

/// <summary>
/// One step in a timeline: the assignment was added or removed.
/// </summary>
public sealed record TimelineStep(bool Added, DateTimeOffset? At, string Ref);

/// <summary>
/// The history of one (organization, holder, role) in Register and in Access Management.
/// <see cref="Problem"/> is null when the two agree.
/// </summary>
public sealed record KeyTimeline(
    Guid ToId,
    Guid RoleId,
    string RoleCode,
    IReadOnlyList<TimelineStep> Register,
    IReadOnlyList<TimelineStep> AccessMgmt,
    string? Problem);

/// <summary>
/// Suspicious behaviour, registered once per (organization, type, key).
/// </summary>
public sealed record VerifyFinding(string Type, string Key, string Details);

/// <summary>
/// The result of comparing an organization's assignment history with Register.
/// </summary>
public sealed record RegisterCheckResult(
    bool Ok,
    string? Details,
    IReadOnlyList<KeyTimeline> Timelines,
    IReadOnlyList<VerifyFinding> Findings,
    int ChangesByOtherSystems);

/// <summary>
/// The data the checks need for a batch of organizations.
/// </summary>
public sealed record VerifyBatchData(
    IReadOnlyList<AmRoleEvent> AmEvents,
    IReadOnlyList<RegisterRoleEvent> RegisterEvents,
    IReadOnlyDictionary<Guid, VerifyEntity> Entities);

/// <summary>
/// One holder of one role in the Enhetsregisteret comparison. <see cref="Note"/> says why a
/// match is uncertain.
/// </summary>
public sealed record BrregRow(string RoleCode, string Holder, bool InBrreg, bool InAccessMgmt, string? Note);

/// <summary>
/// The result of comparing an organization's current assignments with Enhetsregisteret.
/// <see cref="Ok"/> is null when Enhetsregisteret does not know the organization as a main unit.
/// </summary>
public sealed record BrregCheckResult(bool? Ok, string? Details, IReadOnlyList<BrregRow> Rows);

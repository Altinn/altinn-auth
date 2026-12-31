using System.Globalization;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;

namespace Altinn.AccessMgmt.FFB.Jobs;

/// <summary>
/// The rules of the register verification, as pure functions over data loaded by
/// <see cref="RegisterVerifyData"/>. Shared by the single-organization page and the job.
/// </summary>
public static class RegisterVerifyCheck
{
    private const int MaxListedProblems = 10;

    private static readonly HashSet<Guid> SingleHolderRoleIds = RoleConstants.AllEntities()
        .Where(r => RegisterVerifyRules.SingleHolderRoles.Contains(r.Entity.LegacyCode, StringComparer.OrdinalIgnoreCase))
        .Select(r => r.Id)
        .ToHashSet();

    /// <summary>
    /// Reads the creation time from a UUID v7: its first 48 bits are Unix milliseconds.
    /// Returns null for other UUID versions.
    /// </summary>
    public static DateTimeOffset? CommandTime(Guid cmdId)
    {
        var hex = cmdId.ToString("N");
        if (hex[12] != '7')
        {
            return null;
        }

        return DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(hex[..12], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// The short label of a role: its Enhetsregisteret code (DAGL) when it has one, else its code.
    /// </summary>
    public static string RoleLabel(Guid roleId) =>
        RoleConstants.TryGetById(roleId, out var role)
            ? (string.IsNullOrEmpty(role.Entity.LegacyCode) ? role.Entity.Code : role.Entity.LegacyCode.ToUpperInvariant())
            : roleId.ToString();

    /// <summary>
    /// Compares one organization's assignment history with its Register event history, per
    /// (holder, role), on order only: timestamps differ between the two systems. Consecutive
    /// repeats of the same change are collapsed first. Also looks for suspicious behaviour.
    /// <paramref name="am"/> and <paramref name="register"/> hold this organization's events only.
    /// </summary>
    public static RegisterCheckResult EvaluateRegister(
        VerifyOrg org,
        IReadOnlyList<AmRoleEvent> am,
        IReadOnlyList<RegisterRoleEvent> register,
        IReadOnlyDictionary<string, ConstantDefinition<Role>> registerRoles,
        IReadOnlyDictionary<Guid, VerifyEntity> entities)
    {
        var registerByKey = register
            .Where(e => registerRoles.ContainsKey(e.Identifier))
            .GroupBy(e => (e.ToId, RoleId: registerRoles[e.Identifier].Id))
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(e => e.Id).Select(e => new TimelineStep(e.Added, e.At, $"#{e.Id}")).ToList());

        // A delete sorts before a create at the same instant: the old row goes before the new one.
        var accessByKey = am
            .GroupBy(e => (e.ToId, e.RoleId))
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(e => e.At).ThenBy(e => e.Added).Select(e => new TimelineStep(e.Added, e.At, e.AssignmentId.ToString())).ToList());

        var timelines = new List<KeyTimeline>();
        foreach (var key in registerByKey.Keys.Union(accessByKey.Keys))
        {
            var reg = registerByKey.GetValueOrDefault(key) ?? [];
            var acc = accessByKey.GetValueOrDefault(key) ?? [];
            timelines.Add(new KeyTimeline(key.ToId, key.RoleId, RoleLabel(key.RoleId), reg, acc, Compare(reg, acc)));
        }

        timelines = timelines
            .OrderBy(t => t.Problem is null)
            .ThenBy(t => t.RoleCode, StringComparer.Ordinal)
            .ThenBy(t => EntityLabel(entities, t.ToId), StringComparer.Ordinal)
            .ToList();

        var problems = timelines.Where(t => t.Problem is not null).ToList();
        var otherSystems = am.Count(e => e.BySystem is { } s && s != SystemEntityConstants.RegisterImportSystem.Id);

        var details = new List<string>();
        if (problems.Count > 0)
        {
            var listed = problems.Take(MaxListedProblems)
                .Select(t => $"{t.RoleCode} → {EntityLabel(entities, t.ToId)}: {t.Problem}");
            var more = problems.Count > MaxListedProblems ? $" (+{problems.Count - MaxListedProblems} til)" : string.Empty;
            details.Add($"{problems.Count} av {timelines.Count} rolleforhold avviker: {string.Join("; ", listed)}{more}.");
        }

        if (otherSystems > 0)
        {
            details.Add($"{otherSystems} endring(er) i Access Management er gjort av andre enn registerimporten.");
        }

        var findings = FindMultipleSingleRoles(register, am, registerRoles, entities)
            .Concat(FindBlips(registerByKey, am, entities))
            .ToList();

        return new RegisterCheckResult(
            problems.Count == 0,
            details.Count == 0 ? null : string.Join(" ", details),
            timelines,
            findings,
            otherSystems);
    }

    /// <summary>
    /// The holders an organization has of each role now, from its Access Management events.
    /// </summary>
    public static ILookup<Guid, Guid> ActiveHolders(IReadOnlyList<AmRoleEvent> am)
    {
        var removed = am.Where(e => !e.Added).Select(e => e.AssignmentId).ToHashSet();
        return am
            .Where(e => e.Added && !removed.Contains(e.AssignmentId))
            .Select(e => (e.RoleId, e.ToId))
            .Distinct()
            .ToLookup(x => x.RoleId, x => x.ToId);
    }

    /// <summary>
    /// The label of an entity in details text: its name, or its id when it is unknown.
    /// </summary>
    public static string EntityLabel(IReadOnlyDictionary<Guid, VerifyEntity> entities, Guid id) =>
        entities.TryGetValue(id, out var e) && !string.IsNullOrWhiteSpace(e.Name) ? e.Name : id.ToString();

    private static string? Compare(IReadOnlyList<TimelineStep> register, IReadOnlyList<TimelineStep> accessMgmt)
    {
        var reg = Collapse(register);
        var acc = Collapse(accessMgmt);

        if (reg.SequenceEqual(acc))
        {
            return null;
        }

        var regActive = reg.Count > 0 && reg[^1];
        var accActive = acc.Count > 0 && acc[^1];

        return regActive != accActive
            ? $"ulik sluttilstand (Register: {Active(regActive)}, AM: {Active(accActive)})"
            : $"ulik historikk (Register: {Sequence(reg)}, AM: {Sequence(acc)})";
    }

    private static List<bool> Collapse(IReadOnlyList<TimelineStep> steps)
    {
        var result = new List<bool>(steps.Count);
        foreach (var step in steps)
        {
            if (result.Count == 0 || result[^1] != step.Added)
            {
                result.Add(step.Added);
            }
        }

        return result;
    }

    private static string Active(bool active) => active ? "aktiv" : "ikke aktiv";

    private static string Sequence(List<bool> steps) =>
        steps.Count == 0 ? "ingen" : string.Concat(steps.Select(added => added ? "+" : "−"));

    private static string Time(DateTimeOffset? at) =>
        at is { } t ? t.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC" : "ukjent tid";

    private static string HolderKey(Guid roleId, IEnumerable<Guid> holders) =>
        $"{RoleLabel(roleId)}|{string.Join(",", holders.Order())}";

    /// <summary>
    /// Register: walks the events command by command, so a holder swapped within one command
    /// never counts twice, and reports each set of simultaneous holders once. Access
    /// Management: reports the holders now.
    /// </summary>
    private static IEnumerable<VerifyFinding> FindMultipleSingleRoles(
        IReadOnlyList<RegisterRoleEvent> register,
        IReadOnlyList<AmRoleEvent> am,
        IReadOnlyDictionary<string, ConstantDefinition<Role>> registerRoles,
        IReadOnlyDictionary<Guid, VerifyEntity> entities)
    {
        var findings = new Dictionary<string, VerifyFinding>(StringComparer.Ordinal);
        var active = new Dictionary<Guid, HashSet<Guid>>();
        var events = register
            .Where(e => registerRoles.TryGetValue(e.Identifier, out var r) && SingleHolderRoleIds.Contains(r.Id))
            .OrderBy(e => e.Id)
            .ToList();

        for (var i = 0; i < events.Count; i++)
        {
            var e = events[i];
            var roleId = registerRoles[e.Identifier].Id;
            if (!active.TryGetValue(roleId, out var holders))
            {
                holders = [];
                active[roleId] = holders;
            }

            if (e.Added)
            {
                holders.Add(e.ToId);
            }
            else
            {
                holders.Remove(e.ToId);
            }

            var commandEnds = i == events.Count - 1 || events[i + 1].CmdId != e.CmdId;
            if (!commandEnds)
            {
                continue;
            }

            foreach (var (role, set) in active.Where(kv => kv.Value.Count > 1))
            {
                var key = HolderKey(role, set);
                findings.TryAdd(key, new VerifyFinding(
                    RegisterVerifyRules.MultipleSingleRoles,
                    key,
                    $"{RoleLabel(role)}: {set.Count} innehavere samtidig i Register ({string.Join(", ", set.Select(id => EntityLabel(entities, id)))}) fra hendelse #{e.Id}, {Time(e.At)}."));
            }
        }

        foreach (var group in ActiveHolders(am).Where(g => SingleHolderRoleIds.Contains(g.Key) && g.Count() > 1))
        {
            var key = HolderKey(group.Key, group);
            findings.TryAdd(key, new VerifyFinding(
                RegisterVerifyRules.MultipleSingleRoles,
                key,
                $"{RoleLabel(group.Key)}: {group.Count()} innehavere samtidig i Access Management nå ({string.Join(", ", group.Select(id => EntityLabel(entities, id)))})."));
        }

        return findings.Values;
    }

    /// <summary>
    /// Register: an added event followed by a removed event for the same holder and role within
    /// the blip window. Access Management: an assignment deleted within the window, reported
    /// only for holder and role pairs where Register shows no blip, since the import mirrors those.
    /// </summary>
    private static IEnumerable<VerifyFinding> FindBlips(
        IReadOnlyDictionary<(Guid ToId, Guid RoleId), List<TimelineStep>> registerByKey,
        IReadOnlyList<AmRoleEvent> am,
        IReadOnlyDictionary<Guid, VerifyEntity> entities)
    {
        var window = RegisterVerifyRules.BlipWindow;
        var findings = new List<VerifyFinding>();
        var keysWithRegisterBlip = new HashSet<(Guid, Guid)>();

        foreach (var ((toId, roleId), steps) in registerByKey)
        {
            TimelineStep? added = null;
            foreach (var step in steps)
            {
                if (step.Added)
                {
                    added = step;
                    continue;
                }

                if (added is { At: { } from } && step.At is { } to && to - from >= TimeSpan.Zero && to - from < window)
                {
                    keysWithRegisterBlip.Add((toId, roleId));
                    findings.Add(new VerifyFinding(
                        RegisterVerifyRules.RoleBlips24,
                        $"{RoleLabel(roleId)}|{toId}|{added.Ref}",
                        $"{RoleLabel(roleId)} for {EntityLabel(entities, toId)} lagt til {Time(from)} ({added.Ref}) og fjernet {Time(to)} ({step.Ref}) i Register, etter {Duration(to - from)}."));
                }

                added = null;
            }
        }

        var removedAt = am.Where(e => !e.Added).ToDictionary(e => e.AssignmentId, e => e.At);
        foreach (var e in am.Where(e => e.Added))
        {
            if (removedAt.TryGetValue(e.AssignmentId, out var to)
                && to - e.At < window
                && !keysWithRegisterBlip.Contains((e.ToId, e.RoleId)))
            {
                findings.Add(new VerifyFinding(
                    RegisterVerifyRules.RoleBlips24,
                    $"{RoleLabel(e.RoleId)}|{e.ToId}|am:{e.AssignmentId}",
                    $"{RoleLabel(e.RoleId)} for {EntityLabel(entities, e.ToId)} opprettet {Time(e.At)} og slettet {Time(to)} i Access Management, etter {Duration(to - e.At)} (assignment {e.AssignmentId})."));
            }
        }

        return findings;
    }

    private static string Duration(TimeSpan span) =>
        span.TotalHours >= 1 ? $"{span.TotalHours:0.#} t" : span.TotalMinutes >= 1 ? $"{span.TotalMinutes:0} min" : $"{span.TotalSeconds:0} s";
}

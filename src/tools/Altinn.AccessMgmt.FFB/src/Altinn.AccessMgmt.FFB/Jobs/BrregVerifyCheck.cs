using System.Globalization;
using Altinn.AccessMgmt.FFB.Services;

namespace Altinn.AccessMgmt.FFB.Jobs;

/// <summary>
/// Compares an organization's current role assignments with Enhetsregisteret, for the roles in
/// <see cref="RegisterVerifyRules.BrregComparableRoles"/>.
/// </summary>
/// <remarks>
/// A unit holding a role is matched on organization number. The open API identifies a person
/// only by name and date of birth, so persons are matched on date of birth and name, with the
/// order of the names ignored. A person with the same date of birth but a different name counts
/// as an uncertain match: it is listed but does not fail the check.
/// </remarks>
public static class BrregVerifyCheck
{
    private const int MaxListedProblems = 10;

    private static readonly HashSet<string> Comparable = RegisterVerifyRules.BrregComparableRoles
        .Select(c => c.ToUpperInvariant())
        .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Compares the roles from Enhetsregisteret (null when it does not know the organization)
    /// with the organization's Access Management events.
    /// </summary>
    public static BrregCheckResult Evaluate(
        BrregRolesResponse? brreg,
        IReadOnlyList<AmRoleEvent> am,
        IReadOnlyDictionary<Guid, VerifyEntity> entities)
    {
        if (brreg is null)
        {
            return new BrregCheckResult(null, "Finnes ikke som hovedenhet i Enhetsregisteret (underenhet, slettet eller ukjent).", []);
        }

        var fromBrreg = (brreg.Rollegrupper ?? [])
            .SelectMany(g => g.Roller ?? [])
            .Where(r => !r.Fratraadt && !r.Avregistrert && r.Type?.Kode is { } code && Comparable.Contains(code.ToUpperInvariant()))
            .Select(FromBrreg)
            .ToList();

        var fromAccessMgmt = RegisterVerifyCheck.ActiveHolders(am)
            .SelectMany(g => g.Select(toId => (RoleCode: RegisterVerifyCheck.RoleLabel(g.Key), ToId: toId)))
            .Where(x => Comparable.Contains(x.RoleCode))
            .Select(x => FromEntity(x.RoleCode, x.ToId, entities))
            .ToList();

        var rows = new List<BrregRow>();
        foreach (var code in fromBrreg.Select(h => h.RoleCode).Union(fromAccessMgmt.Select(h => h.RoleCode)).Order(StringComparer.Ordinal))
        {
            rows.AddRange(Match(
                fromBrreg.Where(h => h.RoleCode == code).ToList(),
                fromAccessMgmt.Where(h => h.RoleCode == code).ToList()));
        }

        var problems = rows.Where(r => r.InBrreg != r.InAccessMgmt).ToList();
        var uncertain = rows.Count(r => r.Note is not null);

        var details = new List<string>();
        if (problems.Count > 0)
        {
            var listed = problems.Take(MaxListedProblems)
                .Select(r => $"{r.RoleCode} {r.Holder} {(r.InBrreg ? "mangler i Access Management" : "finnes ikke i Enhetsregisteret")}");
            var more = problems.Count > MaxListedProblems ? $" (+{problems.Count - MaxListedProblems} til)" : string.Empty;
            details.Add($"{problems.Count} avvik: {string.Join("; ", listed)}{more}.");
        }

        if (uncertain > 0)
        {
            details.Add($"{uncertain} usikker(e) treff på person der navnet avviker.");
        }

        return new BrregCheckResult(problems.Count == 0, details.Count == 0 ? null : string.Join(" ", details), rows);
    }

    private static IEnumerable<BrregRow> Match(List<Holder> brreg, List<Holder> accessMgmt)
    {
        var rest = new List<Holder>(accessMgmt);

        // Exact matches: same organization number, or same name and date of birth.
        var unmatched = new List<Holder>();
        foreach (var b in brreg)
        {
            var hit = rest.FirstOrDefault(a => b.OrgNo is not null
                ? a.OrgNo == b.OrgNo
                : a.OrgNo is null && a.NameKey == b.NameKey && (a.DateOfBirth is null || b.DateOfBirth is null || a.DateOfBirth == b.DateOfBirth));

            if (hit is null)
            {
                unmatched.Add(b);
                continue;
            }

            rest.Remove(hit);
            yield return new BrregRow(b.RoleCode, b.Label, true, true, null);
        }

        // Uncertain matches: a person with the same date of birth but a different name.
        foreach (var b in unmatched)
        {
            var hit = b.OrgNo is null && b.DateOfBirth is not null
                ? rest.FirstOrDefault(a => a.OrgNo is null && a.DateOfBirth == b.DateOfBirth)
                : null;

            if (hit is null)
            {
                yield return new BrregRow(b.RoleCode, b.Label, true, false, null);
                continue;
            }

            rest.Remove(hit);
            yield return new BrregRow(b.RoleCode, b.Label, true, true, $"usikker: navnet er «{hit.Label}» i Access Management");
        }

        foreach (var a in rest)
        {
            yield return new BrregRow(a.RoleCode, a.Label, false, true, null);
        }
    }

    private static Holder FromBrreg(BrregRole role)
    {
        var code = role.Type!.Kode.ToUpperInvariant();

        if (role.Enhet is { } unit)
        {
            var name = string.Join(" ", unit.Navn ?? []);
            return new Holder(code, unit.Organisasjonsnummer, null, NameKey(name), $"{name} ({unit.Organisasjonsnummer})");
        }

        var n = role.Person?.Navn;
        var fullName = string.Join(" ", new[] { n?.Fornavn, n?.Mellomnavn, n?.Etternavn }.Where(p => !string.IsNullOrWhiteSpace(p)));
        DateOnly? dob = DateOnly.TryParseExact(role.Person?.Fodselsdato, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
        return new Holder(code, null, dob, NameKey(fullName), dob is null ? fullName : $"{fullName} ({dob:yyyy-MM-dd})");
    }

    private static Holder FromEntity(string code, Guid id, IReadOnlyDictionary<Guid, VerifyEntity> entities)
    {
        var entity = entities.GetValueOrDefault(id);
        var name = entity?.Name ?? id.ToString();

        if (!string.IsNullOrWhiteSpace(entity?.OrgNo))
        {
            return new Holder(code, entity.OrgNo, null, NameKey(name), $"{name} ({entity.OrgNo})");
        }

        var dob = entity?.DateOfBirth;
        return new Holder(code, null, dob, NameKey(name), dob is null ? name : $"{name} ({dob:yyyy-MM-dd})");
    }

    // Names in upper case, split into parts and sorted, so "Nordmann Ola" matches "Ola Nordmann".
    private static string NameKey(string name) =>
        string.Join(" ", name.ToUpperInvariant().Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Order(StringComparer.Ordinal));

    private sealed record Holder(string RoleCode, string? OrgNo, DateOnly? DateOfBirth, string NameKey, string Label);
}

using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Data;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.AccessMgmt.PersistenceEF.Models.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Altinn.AccessMgmt.PersistenceEF.Queries;

/// <summary>
/// Resolves the current names of the roles, packages and resources referenced by activity log
/// entries. The log stores ids only for these, so names follow renames and can be served in
/// the caller's language. Roles and packages come from the constants, packages removed from
/// the constants from <see cref="StaticDataIngest.ObsoletePackages"/>, with the database as a
/// fallback for ids neither knows; resources always come from the database. Names
/// read from the database are cached. Ids that resolve to nothing (deleted rows) are left out
/// of the result.
/// </summary>
public sealed class ActivityLogNameResolver(AppDbContext db, IMemoryCache cache)
{
    private const string NameField = "Name";

    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Returns the current names of the given roles.
    /// </summary>
    public Task<IReadOnlyDictionary<Guid, ActivityLogNames>> GetRoleNamesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
        => ResolveAsync(
            ids,
            id => RoleConstants.TryGetById(id, out var definition) ? FromConstant(definition, definition.Entity.Name) : null,
            nameof(Role),
            (missing, ct) => db.Roles.AsNoTracking().Where(r => missing.Contains(r.Id)).Select(r => new BaseName(r.Id, r.Name)).ToListAsync(ct),
            cancellationToken);

    /// <summary>
    /// Returns the current names of the given access packages.
    /// </summary>
    public Task<IReadOnlyDictionary<Guid, ActivityLogNames>> GetPackageNamesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
        => ResolveAsync(
            ids,
            id => PackageConstants.TryGetById(id, out var definition) ? FromConstant(definition, definition.Entity.Name)
                : StaticDataIngest.ObsoletePackages.GetValueOrDefault(id),
            nameof(Package),
            (missing, ct) => db.Packages.AsNoTracking().Where(p => missing.Contains(p.Id)).Select(p => new BaseName(p.Id, p.Name)).ToListAsync(ct),
            cancellationToken);

    /// <summary>
    /// Returns the current names of the given resources.
    /// </summary>
    public Task<IReadOnlyDictionary<Guid, ActivityLogNames>> GetResourceNamesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
        => ResolveAsync(
            ids,
            _ => null,
            nameof(Resource),
            (missing, ct) => db.Resources.AsNoTracking().Where(r => missing.Contains(r.Id)).Select(r => new BaseName(r.Id, r.Name)).ToListAsync(ct),
            cancellationToken);

    private static ActivityLogNames FromConstant<T>(ConstantDefinition<T> definition, string name)
        where T : class, IEntityId
        => new(name, definition.TranslateField("nno", NameField, null), definition.TranslateField("eng", NameField, null));

    private async Task<IReadOnlyDictionary<Guid, ActivityLogNames>> ResolveAsync(
        IEnumerable<Guid> ids,
        Func<Guid, ActivityLogNames> fromConstants,
        string typeName,
        Func<List<Guid>, CancellationToken, Task<List<BaseName>>> loadBaseNames,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, ActivityLogNames>();
        var missing = new List<Guid>();

        foreach (var id in ids.Distinct())
        {
            if (fromConstants(id) is { } constant)
            {
                result[id] = constant;
            }
            else if (cache.TryGetValue(CacheKey(typeName, id), out ActivityLogNames cached))
            {
                result[id] = cached;
            }
            else
            {
                missing.Add(id);
            }
        }

        if (missing.Count == 0)
        {
            return result;
        }

        var baseNames = await loadBaseNames(missing, cancellationToken);
        if (baseNames.Count == 0)
        {
            return result;
        }

        var found = baseNames.Select(b => b.Id).ToList();
        var translations = await db.TranslationEntries.AsNoTracking()
            .Where(t => t.Type == typeName && t.FieldName == NameField && found.Contains(t.Id))
            .Where(t => t.LanguageCode == "nno" || t.LanguageCode == "eng")
            .Select(t => new { t.Id, t.LanguageCode, t.Value })
            .ToListAsync(cancellationToken);

        var translationsById = translations
            .Where(t => !string.IsNullOrWhiteSpace(t.Value))
            .ToLookup(t => t.Id);

        foreach (var baseName in baseNames)
        {
            var entries = translationsById[baseName.Id].ToList();
            var names = new ActivityLogNames(
                baseName.Name,
                entries.Find(t => t.LanguageCode == "nno")?.Value,
                entries.Find(t => t.LanguageCode == "eng")?.Value);

            cache.Set(CacheKey(typeName, baseName.Id), names, CacheDuration);
            result[baseName.Id] = names;
        }

        return result;
    }

    private static string CacheKey(string typeName, Guid id) => $"activitylog-name_{typeName}_{id}";

    private sealed record BaseName(Guid Id, string Name);
}

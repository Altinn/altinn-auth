using System.ComponentModel;
using Altinn.AccessManagement.Core.Helpers.Extensions;
using Altinn.AccessMgmt.Core.Extensions;
using Altinn.AccessMgmt.Core.Services.Contracts;
using Altinn.AccessMgmt.Core.Utils;
using Altinn.AccessMgmt.Core.Utils.Models;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.AccessMgmt.PersistenceEF.Utils;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Altinn.Authorization.Api.Contracts.AccessManagement.Request;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace Altinn.AccessMgmt.Core.Services;

/// <inheritdoc/>
public class PackageService : IPackageService
{
    public AppDbContext DbContext { get; set; }

    public ITranslationService TranslationService { get; set; }

    private readonly HybridCache _cache;

    // Areas, packages and package resources are EF entities with their navigations, several MB serialized, so they
    // never leave this process: no distributed tier, kept by reference, and an explicit local expiration so a short
    // default LocalCacheExpiration from the shared registration cannot evict them.
    private static readonly HybridCacheEntryOptions _cacheOptions = new()
    {
        Expiration = TimeSpan.FromMinutes(10),
        LocalCacheExpiration = TimeSpan.FromMinutes(10),
        Flags = HybridCacheEntryFlags.DisableDistributedCache,
    };

    private static readonly string[] PackageTags = ["package", "resource"];

    public PackageService(AppDbContext appDbContext, ITranslationService translationService, HybridCache cache)
    {
        DbContext = appDbContext;
        TranslationService = translationService;
        _cache = cache;
    }

    private const StringComparison Ic = StringComparison.InvariantCultureIgnoreCase;

    private sealed record ScoringRule(
        string FieldName,
        Func<PackageDto, string> Field,
        Func<string, string, bool> Match,
        int Points);

    private static readonly ScoringRule[] PackageRules =
    [
        new("name.prefix",      p => p.Name,             (f, t) => f.StartsWith(t, Ic), 100),
        new("name",             p => p.Name,             (f, t) => f.Contains(t, Ic),    50),
        new("description",      p => p.Description,      (f, t) => f.Contains(t, Ic),    10),
        new("area.name.prefix", p => p.Area.Name,        (f, t) => f.StartsWith(t, Ic),  25),
        new("area.description", p => p.Area.Description, (f, t) => f.Contains(t, Ic),     5),
    ];

    private static SearchObject<PackageDto> ScorePackage(
        PackageDto package,
        string[] tokens,
        bool searchInResources)
    {
        var fields = new List<SearchField>();

        if (tokens.Length > 1)
        {
            fields.AddRange(ScorePhrase(package, string.Join(' ', tokens)));
        }

        fields.AddRange(ScoreTokens(package, tokens));

        if (searchInResources)
        {
            fields.AddRange(ScoreResources(package.Resources, tokens));
        }

        return new SearchObject<PackageDto>
        {
            Object = package,
            Score = fields.Sum(f => f.Score),
            Fields = fields,
        };
    }

    private static IEnumerable<SearchField> ScorePhrase(PackageDto package, string phrase) =>
        PackageRules
            .Select(rule => (rule, value: rule.Field(package)))
            .Where(t => t.rule.Match(t.value, phrase))
            .Select(t => new SearchField
            {
                Field = t.rule.FieldName + ".phrase",
                Value = t.value,
                Score = t.rule.Points * 2,
            });

    private static IEnumerable<SearchField> ScoreTokens(PackageDto package, string[] tokens) =>
        PackageRules.SelectMany(rule =>
        {
            var value = rule.Field(package);
            return tokens
                .Where(token => rule.Match(value, token))
                .Select(_ => new SearchField
                {
                    Field = rule.FieldName,
                    Value = value,
                    Score = rule.Points,
                });
        });

    private static IEnumerable<SearchField> ScoreResources(IEnumerable<ResourceDto> resources, string[] tokens) =>
        resources.SelectMany(resource => tokens
            .Where(token => resource.Name.Contains(token, Ic))
            .Select(_ => new SearchField
            {
                Field = "resources.name",
                Value = resource.Name,
                Score = 2,
            }));

    public async Task<IEnumerable<SearchObject<PackageDto>>> SimpleSearch(
        string? term,
        bool strict = false,
        List<string>? resourceProviderCodes = null,
        bool searchInResources = false,
        Guid? typeId = null,
        TranslationOptions? translation = null,
        CancellationToken cancellationToken = default)
    {
        translation ??= new TranslationOptions();

        var data = await GetSearchData(
            resourceProviderCodes: resourceProviderCodes,
            typeId: typeId,
            languageCode: translation.LanguageCode,
            allowPartialTranslation: translation.AllowPartial,
            cancellationToken: cancellationToken);

        if (string.IsNullOrWhiteSpace(term))
        {
            return SortedByAreaAndName(data, translation.LanguageCode);
        }

        var tokens = term.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var scored = data
            .Select(p => ScorePackage(p, tokens, searchInResources))
            .Where(s => s.Score > 0);

        if (strict && tokens.Length > 1)
        {
            scored = scored.Where(s => tokens.All(tok =>
                s.Fields.Any(f => f.Value.Contains(tok, Ic))));
        }

        return scored
            .OrderByDescending(s => s.Score)
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<SearchObject<PackageDto>>> FuzzySearch(string? term, List<string>? resourceProviderCodes = null, bool searchInResources = false, Guid? typeId = null, string languageCode = "nob", bool allowPartialTranslation = true, CancellationToken cancellationToken = default)
    {
        var data = await GetSearchData(resourceProviderCodes: resourceProviderCodes, typeId: typeId, languageCode: languageCode, allowPartialTranslation: allowPartialTranslation, cancellationToken: cancellationToken);

        if (string.IsNullOrEmpty(term))
        {
            return SortedByAreaAndName(data, languageCode);
        }

        bool detailed = false;

        var builder = new SearchPropertyBuilder<PackageDto>()
            .Add(pkg => pkg.Name, 2.0, FuzzynessLevel.High)
            .Add(pkg => pkg.Description, 0.8, FuzzynessLevel.Low)
            .Add(pkg => pkg.Area.Name, 1.5, FuzzynessLevel.Medium);
        ////.Add(pkg => pkg.Area.Group.Name, 1.3, FuzzynessLevel.Medium);

        if (searchInResources)
        {
            builder
                .AddCollection(pkg => pkg.Resources, r => r.Name, 1.2, FuzzynessLevel.High, detailed);
            ////.AddCollection(pkg => pkg.Resources, r => r.Description, 0.7, FuzzynessLevel.Low, detailed);
        }

        var results = Utils.FuzzySearch.PerformFuzzySearch(data, term, builder);

        foreach (var res in results.OrderByDescending(t => t.Score))
        {
            Console.WriteLine($"ID: {res.Object.Id}, Name: {res.Object.Name}, Score: {res.Score}");
            foreach (var f in res.Fields.OrderByDescending(t => t.Score))
            {
                if (f.Words.Count > 0)
                {
                    Console.WriteLine($"{f.Field}, Score:{f.Score} , Matches: " + string.Join(" ", f.Words.Select(h => h.IsMatch ? $"[{h.Content}({h.Score})]" : h.Content)));
                }
            }
        }

        return results.OrderByDescending(t => t.Score).ToList();
    }

    /// <summary>
    /// Wraps unscored packages as search results, sorted by translated area name and then package name,
    /// so that packages in the same area come together and in alphabetical order for the given language.
    /// </summary>
    private static List<SearchObject<PackageDto>> SortedByAreaAndName(IEnumerable<PackageDto> packages, string languageCode)
    {
        var comparer = TranslatedNameComparer.ForLanguage(languageCode);

        return packages
            .OrderBy(p => p.Area?.Name, comparer)
            .ThenBy(p => p.Name, comparer)
            .Select(p => new SearchObject<PackageDto> { Object = p, Score = 0, Fields = [] })
            .ToList();
    }

    private async Task<List<PackageDto>> GetSearchData(List<string>? resourceProviderCodes = null, Guid? typeId = null, string languageCode = "nbNO", bool allowPartialTranslation = false, CancellationToken cancellationToken = default)
    {
        bool filterResourceProviders = resourceProviderCodes != null && resourceProviderCodes.Any();

        List<Area> areas = await GetCachedListAsync("package:areas", ct => DbContext.Areas.AsNoTracking().ToListAsync(ct), cancellationToken);
        List<Package> allPackages = await GetCachedListAsync("package:all", ct => DbContext.Packages.AsNoTracking().Include(t => t.EntityType).ToListAsync(ct), cancellationToken);

        var packages = allPackages.Where(p => typeId.HasValue && typeId.Value != Guid.Empty ? p.EntityTypeId == typeId.Value : true);

        var result = new List<PackageDto>();

        List<PackageResource> allPackageResources = await GetCachedListAsync(
            "package:resources",
            ct => DbContext.PackageResources.AsNoTracking()
                .Include(t => t.Resource)
                .Include(t => t.Resource).ThenInclude(t => t.Provider)
                .Include(t => t.Resource).ThenInclude(t => t.Type)
                .ToListAsync(ct),
            cancellationToken);

        var packageResources = allPackageResources
            .Where(pr => filterResourceProviders ? resourceProviderCodes!.Any(code => pr.Resource?.Provider?.Code?.Contains(code, StringComparison.OrdinalIgnoreCase) == true) : true)
            .ToList();
        var resourcesByPackage = packageResources.ToLookup(t => t.PackageId);

        foreach (var package in packages)
        {
            // Skip package if the package does not have a valid filtered resource
            if (filterResourceProviders == true && !resourcesByPackage[package.Id].Any())
            {
                continue;
            }

            result.Add(DtoMapper.Convert(package, areas.First(t => t.Id == package.AreaId), resourcesByPackage[package.Id].Select(t => t.Resource)));
        }

        foreach (var t in result)
        {
            await t.TranslateDeepAsync(TranslationService, languageCode: languageCode, allowPartial: allowPartialTranslation);
        }

        return result;
    }

    /// <summary>
    /// Returns the cached list, or runs the query and caches its result. One query per caller rather than a factory shared
    /// between concurrent misses: the DbContext is request scoped, and a cancelled request must not dispose it under
    /// another request's lookup.
    /// </summary>
    internal async Task<List<T>> GetCachedListAsync<T>(string cacheKey, Func<CancellationToken, Task<List<T>>> query, CancellationToken cancellationToken)
    {
        CachedList<T>? entry = await _cache.GetOrFetchAsync<CachedList<T>>(
            cacheKey,
            async ct => new CachedList<T>(await query(ct)),
            _cacheOptions,
            PackageTags,
            cancellationToken);

        return entry!.Items;
    }

    /// <summary>
    /// Sealed and marked immutable so <see cref="HybridCache"/> keeps the list in memory by reference instead of serializing it.
    /// </summary>
    [ImmutableObject(true)]
    internal sealed class CachedList<T>(List<T> items)
    {
        public List<T> Items { get; } = items;
    }

    /// <inheritdoc/>
    public async Task<PackageDto?> GetPackageByUrnValue(string urnValue, CancellationToken cancellationToken = default)
    {
        if (!urnValue.StartsWith("urn:") && !urnValue.StartsWith(':'))
        {
            urnValue = ":" + urnValue;
        }

        var packages = await DbContext.Packages.AsNoTracking().Where(t => t.Urn.ToLower().EndsWith(urnValue.ToLower())).Include(t => t.Area).Include(t => t.EntityType).ToListAsync(cancellationToken);
        if (packages.Count != 1)
        {
            return null;
        }

        var package = packages.First();

        var resources = await DbContext.PackageResources.AsNoTracking().Where(t => t.PackageId == package.Id).Include(t => t.Resource).Select(t => t.Resource).ToListAsync(cancellationToken);

        return DtoMapper.Convert(package, package.Area, resources);
    }

    /// <inheritdoc/>
    public async Task<PackageDto?> GetPackage(Guid id, CancellationToken cancellationToken = default)
    {
        var package = await DbContext.Packages.AsNoTracking().Include(t => t.Area).Include(t => t.EntityType).SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (package == null)
        {
            return null;
        }

        var resources = await GetDbPackageResources(id, cancellationToken);

        return DtoMapper.Convert(package, package.Area, resources);
    }

    /// <inheritdoc/>
    public async Task<PackageDto?> GetPackage(RequestReferenceDto reference, CancellationToken cancellationToken = default)
    {
        if (reference.Id == null && string.IsNullOrEmpty(reference.ReferenceId))
        {
            return null;
        }

        var package = await DbContext.Packages.AsNoTracking()
            .Include(t => t.Area)
            .Include(t => t.EntityType)
            .WhereIf(reference.Id.HasValue && reference.Id.Value != Guid.Empty, t => t.Id == reference.Id!.Value)
            .WhereIf(!string.IsNullOrEmpty(reference.ReferenceId), t => t.Urn == reference.ReferenceId)
            .SingleAsync(cancellationToken);

        var resources = await GetDbPackageResources(package.Id, cancellationToken);

        return DtoMapper.Convert(package, package.Area, resources);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<PackageDto>> GetPackagesByArea(Guid areaId, CancellationToken cancellationToken)
    {
        var packages = await DbContext.Packages.AsNoTracking().Include(t => t.Area).Include(t => t.Provider).Include(t => t.EntityType).Where(t => t.AreaId == areaId).Include(t => t.Area).ToListAsync(cancellationToken);

        var result = new List<PackageDto>();
        foreach (var package in packages)
        {
            result.Add(DtoMapper.Convert(package, package.Area, await DbContext.PackageResources.AsNoTracking().Where(t => t.PackageId == package.Id).Include(t => t.Resource).Select(t => t.Resource).ToListAsync(cancellationToken)));
        }

        return result;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<AreaGroupDto>> GetHierarchy(CancellationToken cancellationToken = default)
    {
        var groups = await DbContext.AreaGroups.AsNoTracking().Include(t => t.EntityType).ToListAsync(cancellationToken);
        var areas = await DbContext.Areas.AsNoTracking().Include(t => t.Group).ToListAsync(cancellationToken);
        var packages = await DbContext.Packages.AsNoTracking().Include(t => t.Area).Include(t => t.Provider).Include(t => t.EntityType).ToListAsync(cancellationToken);

        var result = groups.Select(group => DtoMapper.Convert(group)).ToList();
        foreach (var grp in result)
        {
            grp.Areas = areas.Where(t => t.GroupId == grp.Id).Select(area => DtoMapper.Convert(area)).ToList();
            foreach (var area in grp.Areas)
            {
                area.Packages = packages.Where(t => t.AreaId == area.Id).Select(package => DtoMapper.Convert(package)).ToList();
            }
        }

        return result;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<AreaGroupDto>> GetAreaGroups(CancellationToken cancellationToken = default)
    {
        return (await DbContext.AreaGroups.AsNoTracking().Include(t => t.EntityType).ToListAsync(cancellationToken)).Select(item => DtoMapper.Convert(item));
    }

    /// <inheritdoc/>
    public async Task<AreaGroupDto?> GetAreaGroup(Guid id, CancellationToken cancellationToken = default)
    {
        var group = await DbContext.AreaGroups.AsNoTracking().Include(t => t.EntityType).SingleOrDefaultAsync(t => t.Id == id, cancellationToken);
        return group == null ? null : DtoMapper.Convert(group);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<AreaDto>> GetAreas(Guid groupId, CancellationToken cancellationToken = default)
    {
        return (await DbContext.Areas.AsNoTracking().Where(t => t.GroupId == groupId).ToListAsync(cancellationToken)).Select(item => DtoMapper.Convert(item));
    }

    /// <inheritdoc/>
    public async Task<AreaDto?> GetArea(Guid id, CancellationToken cancellationToken = default)
    {
        var area = await DbContext.Areas.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, cancellationToken);
        return area == null ? null : DtoMapper.Convert(area);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ResourceDto>> GetPackageResources(Guid packageId, CancellationToken cancellationToken = default)
    {
        return (await GetDbPackageResources(packageId, cancellationToken)).Select(item => DtoMapper.Convert(item));
    }

    private async Task<List<Resource>> GetDbPackageResources(Guid packageId, CancellationToken cancellationToken = default)
    {
        return await DbContext.PackageResources.AsNoTracking()
            .Where(t => t.PackageId == packageId)
            .Include(t => t.Resource)
            .Include(t => t.Resource).ThenInclude(t => t.Provider)
            .Include(t => t.Resource).ThenInclude(t => t.Type)
            .Select(t => t.Resource).ToListAsync(cancellationToken);
    }
}

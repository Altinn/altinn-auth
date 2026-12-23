using Altinn.AccessMgmt.Core.Services;
using Altinn.AccessMgmt.Core.Utils.Models;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.AccessMgmt.PersistenceEF.Utils;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace Altinn.AccessMgmt.Core.Tests.Unit.Services;

/// <summary>
/// Pins the ordering of <see cref="PackageService"/> search results (#4987): an empty search
/// sorts on translated area name and then package name, while a search term keeps score order.
/// The search data is served from a pre-filled cache, so no database is needed.
/// </summary>
[UnitTest]
public class PackageServiceSortingTest
{
    private static readonly Area Okonomi = new() { Id = Guid.CreateVersion7(), Name = "Økonomi", Description = "Område for økonomi" };
    private static readonly Area Bygg = new() { Id = Guid.CreateVersion7(), Name = "Bygg", Description = "Område for bygg" };

    private static readonly List<Package> Packages =
    [
        Pkg("Årsregnskap", Okonomi, "Årsoppgjør og revisjon"),
        Pkg("Revisor", Okonomi, "Ekstern revisjon"),
        Pkg("Ærlig handel", Okonomi, "Handel"),
        Pkg("Tegning", Bygg, "Tegninger"),
        Pkg("Øvrig bygg", Bygg, "Annet"),
        Pkg("Anlegg", Bygg, "Anleggsarbeid"),
    ];

    /// <summary>
    /// English names chosen so that the English order differs from the Norwegian one.
    /// </summary>
    private static readonly Dictionary<string, string> English = new()
    {
        ["Økonomi"] = "Accounting",
        ["Bygg"] = "Construction",
        ["Årsregnskap"] = "Annual accounts",
        ["Revisor"] = "Auditor",
        ["Ærlig handel"] = "Fair trade",
        ["Tegning"] = "Drawings",
        ["Øvrig bygg"] = "Other building",
        ["Anlegg"] = "Civil works",
    };

    private static readonly string[] ExpectedBokmal =
        ["Anlegg", "Tegning", "Øvrig bygg", "Revisor", "Ærlig handel", "Årsregnskap"];

    private static readonly string[] ExpectedEnglish =
        ["Annual accounts", "Auditor", "Fair trade", "Civil works", "Drawings", "Other building"];

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SimpleSearch_EmptyTerm_SortsByAreaNameThenPackageName(string term)
    {
        var result = await CreateService().SimpleSearch(term, translation: new TranslationOptions("nob"), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(ExpectedBokmal, Names(result));
        Assert.All(result, r => Assert.Equal(0, r.Score));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task FuzzySearch_EmptyTerm_SortsByAreaNameThenPackageName(string term)
    {
        var result = await CreateService().FuzzySearch(term, languageCode: "nob", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(ExpectedBokmal, Names(result));
    }

    [Fact]
    public async Task SimpleSearch_EmptyTerm_English_SortsOnTranslatedNames()
    {
        var result = await CreateService().SimpleSearch(null, translation: new TranslationOptions("eng"), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(ExpectedEnglish, Names(result));
    }

    [Fact]
    public async Task FuzzySearch_EmptyTerm_English_SortsOnTranslatedNames()
    {
        var result = await CreateService().FuzzySearch(null, languageCode: "eng", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(ExpectedEnglish, Names(result));
    }

    [Fact]
    public async Task SimpleSearch_WithTerm_KeepsScoreOrder()
    {
        // "Revisor" matches on name prefix (100) and name (50); "Årsregnskap" only on description (10).
        var result = (await CreateService().SimpleSearch("rev", translation: new TranslationOptions("nob"), cancellationToken: TestContext.Current.CancellationToken)).ToList();

        Assert.Equal(["Revisor", "Årsregnskap"], result.Select(r => r.Object.Name));
        Assert.True(result[0].Score > result[1].Score);
    }

    private static Package Pkg(string name, Area area, string description) =>
        new() { Id = Guid.CreateVersion7(), Name = name, Description = description, AreaId = area.Id };

    private static string[] Names(IEnumerable<SearchObject<PackageDto>> result) =>
        result.Select(r => r.Object.Name).ToArray();

    private static PackageService CreateService()
    {
        HybridCache cache = new ServiceCollection().AddHybridCache().Services.BuildServiceProvider().GetRequiredService<HybridCache>();
        Fill(cache, "package:areas", new List<Area> { Okonomi, Bygg });
        Fill(cache, "package:all", Packages);
        Fill(cache, "package:resources", new List<PackageResource>());

        return new PackageService(appDbContext: null, new NameTranslationService(), cache);
    }

    private static void Fill<T>(HybridCache cache, string key, List<T> items) =>
        cache.SetAsync(key, new PackageService.CachedList<T>(items)).AsTask().GetAwaiter().GetResult();

    /// <summary>
    /// Translates package and area names to English for "eng" and leaves everything else as is.
    /// </summary>
    private sealed class NameTranslationService : ITranslationService
    {
        public ValueTask<T> TranslateAsync<T>(T source, string languageCode, bool allowPartial = true)
        {
            if (languageCode == "eng")
            {
                switch (source)
                {
                    case PackageDto p when English.TryGetValue(p.Name, out var name):
                        p.Name = name;
                        break;
                    case AreaDto a when English.TryGetValue(a.Name, out var name):
                        a.Name = name;
                        break;
                }
            }

            return ValueTask.FromResult(source);
        }

        public T Translate<T>(T source, string languageCode, bool allowPartial = true) => source;

        public ValueTask<(bool Success, T Result)> TryTranslateAsync<T>(T source, string languageCode)
            => ValueTask.FromResult((true, source));

        public ValueTask<IEnumerable<T>> TranslateCollectionAsync<T>(IEnumerable<T> sources, string languageCode, bool allowPartial = true)
            => ValueTask.FromResult(sources);

        public Task UpsertTranslationAsync(TranslationEntry translationEntry, Guid changedBy, Guid changedBySystem, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}

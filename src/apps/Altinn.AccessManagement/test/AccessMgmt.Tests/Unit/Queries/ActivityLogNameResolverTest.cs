using Altinn.AccessMgmt.PersistenceEF.Data;
using Altinn.AccessMgmt.PersistenceEF.Queries;
using Microsoft.Extensions.Caching.Memory;

namespace Altinn.AccessManagement.Tests.Unit.Queries;

/// <summary>
/// Pins that <see cref="ActivityLogNameResolver"/> names a package that <c>RemoveObsoletePackages</c>
/// has deleted from the database, so old activity log entries for it keep a name.
/// </summary>
[UnitTest]
public class ActivityLogNameResolverTest
{
    [Fact]
    public async Task GetPackageNames_ObsoletePackage_ResolvesFromCodeWithoutDatabase()
    {
        var id = StaticDataIngest.ObsoletePackageIds[0];

        // No database: the name must come from code, since the package row is deleted.
        var resolver = new ActivityLogNameResolver(null!, new MemoryCache(new MemoryCacheOptions()));

        var names = await resolver.GetPackageNamesAsync([id], TestContext.Current.CancellationToken);

        Assert.Equal("Konkursbo administrator", names[id].For("nob"));
        Assert.Equal("Konkursbu administrator", names[id].For("nno"));
        Assert.Equal("Bankruptcy estate administrator", names[id].For("eng"));
    }

    [Fact]
    public void ObsoletePackages_EveryEntryHasNamesInAllLanguages()
    {
        Assert.NotEmpty(StaticDataIngest.ObsoletePackages);
        Assert.All(StaticDataIngest.ObsoletePackages.Values, n =>
        {
            Assert.False(string.IsNullOrWhiteSpace(n.Nob));
            Assert.False(string.IsNullOrWhiteSpace(n.Nno));
            Assert.False(string.IsNullOrWhiteSpace(n.Eng));
        });
    }
}

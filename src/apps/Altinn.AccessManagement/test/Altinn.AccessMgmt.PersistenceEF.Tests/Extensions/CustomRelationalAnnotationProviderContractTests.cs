using System.Reflection;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations;

namespace Altinn.AccessMgmt.PersistenceEF.Tests.Extensions;

/// <summary>
/// Documents the EF1001 contract that <see cref="CustomRelationalAnnotationProvider"/> depends on.
/// It derives from <c>Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Internal.NpgsqlAnnotationProvider</c>,
/// which Npgsql has marked internal and can move, rename or reshape on any upgrade of
/// <c>Npgsql.EntityFrameworkCore.PostgreSQL</c>. A removal is a compile error in the production
/// project; these tests cover the quieter changes, as
/// <see cref="CustomMigrationsSqlGeneratorContractTests"/> does for the SQL generator.
/// </summary>
/// <remarks>
/// If one fails, the provider stops showing the activity log script version to the model differ,
/// and <c>dotnet ef migrations add</c> silently scaffolds nothing when a trigger script changes.
/// </remarks>
[UnitTest]
public class CustomRelationalAnnotationProviderContractTests
{
    private const string BaseProviderFullName =
        "Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Internal.NpgsqlAnnotationProvider";

    [Fact]
    public void Provider_DerivesFromTheNpgsqlProvider_SoItsOwnAnnotationsAreKept()
    {
        Assert.Equal(BaseProviderFullName, typeof(CustomRelationalAnnotationProvider).BaseType?.FullName);
        Assert.NotNull(typeof(NpgsqlMigrationsSqlGenerator).Assembly.GetType(BaseProviderFullName));
    }

    [Fact]
    public void Constructor_TakesOnlyTheRelationalDependencies()
    {
        var ctor = Assert.Single(typeof(CustomRelationalAnnotationProvider).GetConstructors(
            BindingFlags.Public | BindingFlags.Instance));

        var parameter = Assert.Single(ctor.GetParameters());
        Assert.Equal(typeof(RelationalAnnotationProviderDependencies), parameter.ParameterType);
    }

    [Fact]
    public void TableOverride_IsTheMethodTheRelationalModelCalls()
    {
        var method = typeof(CustomRelationalAnnotationProvider).GetMethod(
            nameof(IRelationalAnnotationProvider.For),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
            binder: null,
            types: [typeof(ITable), typeof(bool)],
            modifiers: null);

        Assert.NotNull(method);
        Assert.NotEqual(method, method!.GetBaseDefinition());
    }
}

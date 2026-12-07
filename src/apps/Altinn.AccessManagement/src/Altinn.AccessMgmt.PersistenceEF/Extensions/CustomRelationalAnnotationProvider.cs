using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Internal;

namespace Altinn.AccessMgmt.PersistenceEF.Extensions;

/// <summary>
/// Copies the <see cref="ActivityLogExtensions.AnnotationName"/> annotation from an entity type to
/// its table in the relational model. The EF model differ compares tables, not entity types, so
/// without this a changed annotation value is written to the model snapshot but gives no migration
/// operation. With it, <c>dotnet ef migrations add</c> scaffolds an <c>AlterTable</c> for the table,
/// which <see cref="CustomMigrationsSqlGenerator"/> answers by emitting the table's trigger scripts.
/// </summary>
/// <remarks>
/// <see cref="NpgsqlAnnotationProvider"/> is flagged internal API by Npgsql (EF1001) and can move
/// or change across upgrades of <c>Npgsql.EntityFrameworkCore.PostgreSQL</c>. Deriving from it is
/// unavoidable: replacing <see cref="IRelationalAnnotationProvider"/> with anything else would drop
/// the provider's own annotations. <c>CustomRelationalAnnotationProviderContractTests</c> pins it.
/// </remarks>
#pragma warning disable EF1001 // Internal Npgsql provider API — see XML doc above; covered by a regression test in PersistenceEF.Tests.
public class CustomRelationalAnnotationProvider : NpgsqlAnnotationProvider
{
    public CustomRelationalAnnotationProvider(RelationalAnnotationProviderDependencies dependencies)
        : base(dependencies)
    {
    }

    /// <inheritdoc />
    public override IEnumerable<IAnnotation> For(ITable table, bool designTime)
    {
        foreach (var annotation in base.For(table, designTime))
        {
            yield return annotation;
        }

        // Only the design-time model is compared by the differ; the runtime model has no use for it.
        if (!designTime)
        {
            yield break;
        }

        var version = table.EntityTypeMappings
            .Select(mapping => mapping.TypeBase.FindAnnotation(ActivityLogExtensions.AnnotationName)?.Value)
            .FirstOrDefault(value => value is not null);

        if (version is not null)
        {
            yield return new Annotation(ActivityLogExtensions.AnnotationName, version);
        }
    }
}
#pragma warning restore EF1001

public static class TriggerMigrationExtensions
{
    /// <summary>
    /// Registers the two services that make migrations carry the trigger SQL:
    /// <see cref="CustomMigrationsSqlGenerator"/>, which emits it, and
    /// <see cref="CustomRelationalAnnotationProvider"/>, which lets the model differ see when the
    /// activity log scripts of a table have changed. Every <c>AppDbContext</c> that scaffolds or
    /// applies migrations must use both, or the model and its snapshot are compared differently
    /// at design time and at run time.
    /// </summary>
    public static TBuilder UseTriggerMigrations<TBuilder>(this TBuilder options)
        where TBuilder : DbContextOptionsBuilder
    {
        options
            .ReplaceService<IMigrationsSqlGenerator, CustomMigrationsSqlGenerator>()
            .ReplaceService<IRelationalAnnotationProvider, CustomRelationalAnnotationProvider>();

        return options;
    }
}

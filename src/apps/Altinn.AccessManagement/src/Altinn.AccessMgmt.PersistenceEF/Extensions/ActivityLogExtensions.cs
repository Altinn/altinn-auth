using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Altinn.AccessMgmt.PersistenceEF.Extensions;

public static class ActivityLogExtensions
{
    public const string AnnotationName = "Altinn:ActivityLogVersion";

    public const string PartitionAnnotationName = "Altinn:PartitionByRangeColumn";

    /// <summary>
    /// Marks the entity for activity logging. <see cref="CustomMigrationsSqlGenerator"/> emits the
    /// table's trigger scripts from <see cref="ActivityLogTriggerScripts"/> whenever a migration
    /// operation touches the table. Call it after the table name is set.
    /// </summary>
    /// <remarks>
    /// To change what a trigger logs, edit the function in <see cref="ActivityLogTriggerScripts"/> and
    /// run <c>dotnet ef migrations add</c>. Nothing is written by hand:
    /// <list type="bullet">
    /// <item>The annotation value is <see cref="ActivityLogTriggerScripts.ScriptVersion"/>, a hash of
    /// the table's script text, so an edit changes the model. <see cref="CustomRelationalAnnotationProvider"/>
    /// shows the value to the model differ, which scaffolds an <c>AlterTable</c> for exactly the tables
    /// whose scripts changed, and the generator re-emits their scripts. A script edit without a
    /// migration leaves the model with pending changes, which fails <c>MigrateAsync</c> and the
    /// contract tests.</item>
    /// <item>Functions are replaced on every emit. Triggers are created only if they do not exist,
    /// and never need replacing: they have no <c>WHEN</c> condition and name no columns. Which
    /// updates are logged is set where the update function is registered, as the properties given to
    /// <c>LogWhenChanged</c>: add or remove a property there to change it.</item>
    /// <item>The scripts are not versioned, so <c>Down</c> emits the current text too, and the original
    /// activity log migration emits it before later columns exist. Read a column added after that
    /// migration through <c>to_jsonb(OLD)</c>/<c>to_jsonb(NEW)</c>; the contract tests reject a direct
    /// reference.</item>
    /// </list>
    /// A new activity-logged table needs its scripts registered in <see cref="ActivityLogTriggerScripts"/>;
    /// its triggers are then created by the scaffolded operation for the table. Changing a trigger
    /// definition itself (timing, deferral) is the one case that still needs a hand-written
    /// <c>DROP TRIGGER</c> in the migration.
    /// </remarks>
    public static EntityTypeBuilder EnableActivityLog(this EntityTypeBuilder builder)
    {
        var table = builder.Metadata.GetTableName();
        var schema = builder.Metadata.GetSchema();

        if (string.IsNullOrWhiteSpace(table) || string.IsNullOrWhiteSpace(schema))
        {
            throw new InvalidOperationException(
                $"EnableActivityLog() needs the table of '{builder.Metadata.Name}'. Call ToDefaultTable() or ToTable() first.");
        }

        builder.HasAnnotation(AnnotationName, ActivityLogTriggerScripts.ScriptVersion(schema, table));

        return builder;
    }

    /// <summary>
    /// Declares that the table must be created with <c>PARTITION BY RANGE (columnName)</c>.
    /// Handled by <see cref="CustomMigrationsSqlGenerator"/>, since EF Core cannot emit
    /// partitioned-table DDL itself. Partitions are created by SQL in the migration.
    /// </summary>
    public static EntityTypeBuilder<TEntity> HasPartitionByRange<TEntity>(this EntityTypeBuilder<TEntity> builder, string columnName)
        where TEntity : class
    {
        builder.HasAnnotation(PartitionAnnotationName, columnName.ToLowerInvariant());

        return builder;
    }

    /// <summary>
    /// The script version the entity was annotated with, or <c>null</c> when it is not activity logged.
    /// Models from migrations older than the script hash hold a number here.
    /// </summary>
    public static string? GetActivityLogVersion(this IEntityType entityType)
    {
        return entityType.FindAnnotation(AnnotationName)?.Value?.ToString();
    }
}

public static class ActivityLogEFConfiguration
{
    /// <summary>
    /// No longer drives anything: the annotation value is <see cref="ActivityLogTriggerScripts.ScriptVersion"/>.
    /// Kept because the migrations written before that reference it. Do not use it in new code.
    /// </summary>
    public const int Version = 2;
}

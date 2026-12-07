using System.Text.RegularExpressions;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Altinn.AccessMgmt.PersistenceEF.Tests.Extensions;

/// <summary>
/// Pins the contract between the EF model and the activity log trigger machinery:
/// every entity marked with <see cref="ActivityLogExtensions.EnableActivityLog"/> must have
/// hand-written trigger SQL registered in <see cref="ActivityLogTriggerScripts"/> (and vice
/// versa), and the activitylog table itself must stay range-partitioned on "when" with the
/// partition column leading the primary key. A mismatch surfaces here instead of as a failed
/// migration or silently missing triggers.
/// </summary>
[UnitTest]
public class ActivityLogContractTests
{
    private static readonly Lazy<IModel> Model = new(() =>
    {
        using var context = CreateContext();
        return context.Model;
    });

    // Never connects: the model, its snapshot and the differ are all in memory.
    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=activitylog-contract-test")
            .UseTriggerMigrations()
            .Options;

        return new AppDbContext(options);
    }

    private static readonly string[] TablesWithUpdateTriggers =
    [
        "assignmentinstance",
        "requestassignmentpackage",
        "requestassignmentresource",
    ];

    [Fact]
    public void AnnotatedEntities_MatchTriggerScriptRegistryExactly()
    {
        var annotatedTables = Model.Value.GetEntityTypes()
            .Where(t => t.FindAnnotation(ActivityLogExtensions.AnnotationName) is not null)
            .Select(t => t.GetTableName())
            .Order()
            .ToList();

        Assert.Equal(ActivityLogTriggerScripts.Tables.Order(), annotatedTables);
    }

    [Fact]
    public void ActivityLogTable_IsPartitionedOnWhen_WithPartitionColumnLeadingThePrimaryKey()
    {
        var entityType = Model.Value.FindEntityType(typeof(ActivityLog));

        Assert.NotNull(entityType);
        Assert.Equal("when", entityType!.FindAnnotation(ActivityLogExtensions.PartitionAnnotationName)?.Value);

        var primaryKey = entityType.FindPrimaryKey();
        Assert.NotNull(primaryKey);
        Assert.Equal([nameof(ActivityLog.When), nameof(ActivityLog.Id)], primaryKey!.Properties.Select(p => p.Name));
    }

    [Fact]
    public void ActivityLogTable_HasNoAuditOrActivityLogTriggersOfItsOwn()
    {
        var entityType = Model.Value.FindEntityType(typeof(ActivityLog));

        Assert.NotNull(entityType);
        Assert.Null(entityType!.FindAnnotation(AuditExtensions.AnnotationName));
        Assert.Null(entityType.FindAnnotation(ActivityLogExtensions.AnnotationName));
    }

    [Fact]
    public void RegistryScripts_ContainExpectedTriggersAndTheMissingTableGuard()
    {
        foreach (var table in ActivityLogTriggerScripts.Tables)
        {
            var sql = string.Join("\n", ActivityLogTriggerScripts.ForTable("dbo", table));

            Assert.Contains($"activitylog_{table}_insert_fn", sql);
            Assert.Contains($"activitylog_{table}_insert_trg", sql);
            Assert.Contains($"activitylog_{table}_delete_fn", sql);

            // Delete triggers must stay deferred so DB-level cascades resolve parent
            // snapshots from history written earlier in the same transaction.
            Assert.Contains($"CREATE CONSTRAINT TRIGGER activitylog_{table}_delete_trg", sql);
            Assert.Contains("DEFERRABLE INITIALLY DEFERRED", sql);
            Assert.Equal(TablesWithUpdateTriggers.Contains(table), sql.Contains($"activitylog_{table}_update_trg"));

            Assert.Contains("INSERT INTO dbo.activitylog", sql);
            Assert.Contains("IF to_regclass('dbo.activitylog') IS NULL THEN RETURN NULL; END IF;", sql);
        }
    }

    [Fact]
    public void TriggerDefinitions_HaveNoConditionSoTheyNeverNeedReplacing()
    {
        // A trigger is created only if it does not exist, so a changed definition would never reach
        // an existing database. Which updates are logged is decided by the function instead.
        foreach (var table in ActivityLogTriggerScripts.Tables)
        {
            var triggers = ActivityLogTriggerScripts.ForTable("dbo", table)
                .Where(s => !s.StartsWith("CREATE OR REPLACE FUNCTION", StringComparison.Ordinal))
                .ToList();

            Assert.NotEmpty(triggers);
            Assert.All(triggers, trigger =>
            {
                Assert.DoesNotContain("WHEN", trigger, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("OLD.", trigger, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("NEW.", trigger, StringComparison.OrdinalIgnoreCase);
            });
        }
    }

    [Theory]
    [InlineData("assignmentinstance", "IF v_old->'assignmentid' IS NOT DISTINCT FROM v_new->'assignmentid' THEN RETURN NULL; END IF;")]
    [InlineData("requestassignmentpackage", "IF v_old->'status' IS NOT DISTINCT FROM v_new->'status' THEN RETURN NULL; END IF;")]
    [InlineData("requestassignmentresource", "IF v_old->'status' IS NOT DISTINCT FROM v_new->'status' AND v_old->'requestedrightkeys' IS NOT DISTINCT FROM v_new->'requestedrightkeys' THEN RETURN NULL; END IF;")]
    public void UpdateFunctions_ReturnBeforeLoggingWhenNoLoggedColumnChanged(string table, string earlyReturn)
    {
        var function = Assert.Single(
            ActivityLogTriggerScripts.ForTable("dbo", table),
            s => s.StartsWith($"CREATE OR REPLACE FUNCTION dbo.activitylog_{table}_update_fn()", StringComparison.Ordinal));

        // Generated by LogWhenChanged from the properties listed where the function is registered.
        var guard = "DECLARE v_old jsonb := to_jsonb(OLD); v_new jsonb := to_jsonb(NEW); BEGIN " + earlyReturn + " END;";
        var guardAt = function.IndexOf(guard, StringComparison.Ordinal);
        Assert.True(guardAt >= 0, $"The update function for {table} must return early for updates that are not logged.");

        // Nothing else comes first: every other statement can then rely on a logged change.
        var body = function[(function.IndexOf("\nBEGIN", StringComparison.Ordinal) + "\nBEGIN".Length)..guardAt];
        Assert.True(string.IsNullOrWhiteSpace(body), $"The early return must be the first statement in the update function for {table}.");
    }

    [Fact]
    public void UpdateFunctions_AreAllCompletedByLogWhenChanged()
    {
        // An update trigger has no condition, so a function without the generated early return
        // would log every update. A placeholder left in the text would not even be valid SQL.
        foreach (var table in ActivityLogTriggerScripts.Tables)
        {
            var scripts = ActivityLogTriggerScripts.ForTable("dbo", table);

            Assert.All(scripts, script => Assert.DoesNotContain(ActivityLogTriggerScripts.ChangeGuardPlaceholder, script, StringComparison.Ordinal));
            Assert.All(
                scripts.Where(script => script.StartsWith($"CREATE OR REPLACE FUNCTION dbo.activitylog_{table}_update_fn()", StringComparison.Ordinal)),
                function => Assert.Contains("v_old jsonb := to_jsonb(OLD)", function, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Scripts_ReadOnlyExistingColumnsThroughJson()
    {
        // A column read as to_jsonb(OLD)->'name' is not checked by PostgreSQL: a misspelled or
        // renamed column gives NULL on both sides, which reads as "not changed" and logs nothing.
        foreach (var table in ActivityLogTriggerScripts.Tables)
        {
            var entityType = Model.Value.GetEntityTypes().Single(t => t.GetTableName() == table && t.GetSchema() == "dbo");
            var columns = entityType.GetProperties()
                .Select(p => p.GetColumnName())
                .ToHashSet(StringComparer.Ordinal);

            var sql = string.Join("\n", ActivityLogTriggerScripts.ForTable("dbo", table));
            var referenced = Regex.Matches(sql, @"(?:to_jsonb\((?:OLD|NEW)\)|\bv_old|\bv_new)\s*->>?\s*'([^']+)'")
                .Select(m => m.Groups[1].Value)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            Assert.All(referenced, column =>
            {
                var message = $"The scripts for {table} read '{column}' from the row as JSON, but dbo.{table} has no such column.";

                Assert.True(columns.Contains(column), message);
            });
        }

        // The check has something to catch.
        Assert.Contains("v_old->'assignmentid'", string.Join("\n", ActivityLogTriggerScripts.ForTable("dbo", "assignmentinstance")));
    }

    [Fact]
    public void Annotation_IsTheScriptVersionOfTheTable_AndReachesTheModelDiffer()
    {
        using var context = CreateContext();
        var relationalModel = context.GetService<IDesignTimeModel>().Model.GetRelationalModel();

        foreach (var table in ActivityLogTriggerScripts.Tables)
        {
            var version = ActivityLogTriggerScripts.ScriptVersion("dbo", table);
            Assert.Matches("^[0-9a-f]{16}$", version);

            var entityType = Model.Value.GetEntityTypes().Single(t => t.GetTableName() == table && t.GetSchema() == "dbo");
            Assert.Equal(version, entityType.GetActivityLogVersion());

            // The differ compares tables, so the value must also be on the table. Without it,
            // dotnet ef migrations add scaffolds nothing when a script changes.
            var relationalTable = relationalModel.FindTable(table, "dbo");
            Assert.NotNull(relationalTable);
            Assert.Equal(version, relationalTable!.FindAnnotation(ActivityLogExtensions.AnnotationName)?.Value);
        }
    }

    [Fact]
    public void Model_HasNoPendingChanges()
    {
        const string Message =
            "The model differs from the last migration. If a script in ActivityLogTriggerScripts was edited, " +
            "run dotnet ef migrations add: it scaffolds the AlterTable that re-emits the scripts.";

        using var context = CreateContext();

        Assert.False(context.Database.HasPendingModelChanges(), Message);
    }

    [Fact]
    public void Scripts_NameOnlyColumnsThatExistedWhenTheActivityLogWasInstalled()
    {
        // The scripts are not versioned: on a fresh database the ActivityLog migration emits the
        // current text, before any later column exists, and a rollback past a column leaves the
        // current function behind. OLD.column / NEW.column fails there the moment the statement
        // runs, so a later column must be read through to_jsonb(OLD) / to_jsonb(NEW).
        var installedModel = new Altinn.AccessMgmt.PersistenceEF.Migrations.ActivityLog().TargetModel;

        foreach (var table in ActivityLogTriggerScripts.Tables)
        {
            var entityType = installedModel.GetEntityTypes().Single(t => t.GetTableName() == table && t.GetSchema() == "dbo");
            var installedColumns = entityType.GetProperties()
                .Select(p => p.GetColumnName())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var sql = string.Join("\n", ActivityLogTriggerScripts.ForTable("dbo", table));
            var referenced = Regex.Matches(sql, @"\b(?:OLD|NEW)\.([A-Za-z_][A-Za-z0-9_]*)", RegexOptions.IgnoreCase)
                .Select(m => m.Groups[1].Value)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            Assert.NotEmpty(referenced);
            Assert.All(referenced, column =>
            {
                var message =
                    $"The scripts for {table} name the column '{column}' as OLD.{column} or NEW.{column}, but it was added after " +
                    $"the activity log. Read it as to_jsonb(OLD)->'{column}' / to_jsonb(NEW)->'{column}'.";

                Assert.True(installedColumns.Contains(column), message);
            });
        }

        // The check has something to catch: this column is used by the scripts and came later.
        var requestResource = installedModel.GetEntityTypes().Single(t => t.GetTableName() == "requestassignmentresource" && t.GetSchema() == "dbo");
        Assert.DoesNotContain("requestedrightkeys", requestResource.GetProperties().Select(p => p.GetColumnName()));
        Assert.Contains("to_jsonb(NEW)->'requestedrightkeys'", string.Join("\n", ActivityLogTriggerScripts.ForTable("dbo", "requestassignmentresource")));
    }

    [Fact]
    public void ForTable_UnknownTableOrSchema_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => ActivityLogTriggerScripts.ForTable("dbo", "entity"));
        Assert.Throws<InvalidOperationException>(() => ActivityLogTriggerScripts.ForTable("dbo_history", "assignment"));
    }
}

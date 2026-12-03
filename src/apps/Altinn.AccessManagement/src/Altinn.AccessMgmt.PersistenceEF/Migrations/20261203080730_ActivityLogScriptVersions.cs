using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Altinn.AccessMgmt.PersistenceEF.Migrations
{
    /// <summary>
    /// Moves the activity log annotation from a hand-bumped version number to a hash of each table's
    /// trigger scripts (<c>ActivityLogTriggerScripts.ScriptVersion</c>), and re-emits the scripts for
    /// all ten tables. From here on a script edit changes the model, so <c>dotnet ef migrations add</c>
    /// scaffolds the AlterTable operations by itself.
    /// </summary>
    /// <remarks>
    /// Everything except the <c>DROP TRIGGER</c> statements is scaffolded. The three update triggers
    /// are dropped because existing databases have them with a <c>WHEN</c> condition, and a trigger is
    /// created only if it does not exist. The AlterTable operations create them again without a
    /// condition; the update functions decide what is logged. That is the last hand-written drop:
    /// the triggers have nothing left that can change.
    /// </remarks>
    public partial class ActivityLogScriptVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS activitylog_assignmentinstance_update_trg ON dbo.assignmentinstance;
                DROP TRIGGER IF EXISTS activitylog_requestassignmentpackage_update_trg ON dbo.requestassignmentpackage;
                DROP TRIGGER IF EXISTS activitylog_requestassignmentresource_update_trg ON dbo.requestassignmentresource;
                """);

            migrationBuilder.AlterTable(
                name: "requestassignmentresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "6df02cb1ccb22342")
                .OldAnnotation("Altinn:ActivityLogVersion", 2);

            migrationBuilder.AlterTable(
                name: "requestassignmentpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "7d665ce0d4740de9")
                .OldAnnotation("Altinn:ActivityLogVersion", 2);

            migrationBuilder.AlterTable(
                name: "requestassignment",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "568bdeb7abf7c85d")
                .OldAnnotation("Altinn:ActivityLogVersion", 2);

            migrationBuilder.AlterTable(
                name: "delegationresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "31882f87fe7ecbf3")
                .OldAnnotation("Altinn:ActivityLogVersion", 2);

            migrationBuilder.AlterTable(
                name: "delegationpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "fc45ca6427fb12ad")
                .OldAnnotation("Altinn:ActivityLogVersion", 2);

            migrationBuilder.AlterTable(
                name: "delegation",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "74bcd0018bdd2ab0")
                .OldAnnotation("Altinn:ActivityLogVersion", 2);

            migrationBuilder.AlterTable(
                name: "assignmentresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "6377108fc0126eeb")
                .OldAnnotation("Altinn:ActivityLogVersion", 2);

            migrationBuilder.AlterTable(
                name: "assignmentpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "921ff5d4bc31df14")
                .OldAnnotation("Altinn:ActivityLogVersion", 2);

            migrationBuilder.AlterTable(
                name: "assignmentinstance",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "84f9c528efda68dc")
                .OldAnnotation("Altinn:ActivityLogVersion", 2);

            migrationBuilder.AlterTable(
                name: "assignment",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "08b85707557212a5")
                .OldAnnotation("Altinn:ActivityLogVersion", 2);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The scripts are not versioned, so these operations emit the current scripts as well.
            // The triggers stay without a condition and the functions keep filtering: nothing to restore.
            migrationBuilder.AlterTable(
                name: "requestassignmentresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", 2)
                .OldAnnotation("Altinn:ActivityLogVersion", "6df02cb1ccb22342");

            migrationBuilder.AlterTable(
                name: "requestassignmentpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", 2)
                .OldAnnotation("Altinn:ActivityLogVersion", "7d665ce0d4740de9");

            migrationBuilder.AlterTable(
                name: "requestassignment",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", 2)
                .OldAnnotation("Altinn:ActivityLogVersion", "568bdeb7abf7c85d");

            migrationBuilder.AlterTable(
                name: "delegationresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", 2)
                .OldAnnotation("Altinn:ActivityLogVersion", "31882f87fe7ecbf3");

            migrationBuilder.AlterTable(
                name: "delegationpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", 2)
                .OldAnnotation("Altinn:ActivityLogVersion", "fc45ca6427fb12ad");

            migrationBuilder.AlterTable(
                name: "delegation",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", 2)
                .OldAnnotation("Altinn:ActivityLogVersion", "74bcd0018bdd2ab0");

            migrationBuilder.AlterTable(
                name: "assignmentresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", 2)
                .OldAnnotation("Altinn:ActivityLogVersion", "6377108fc0126eeb");

            migrationBuilder.AlterTable(
                name: "assignmentpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", 2)
                .OldAnnotation("Altinn:ActivityLogVersion", "921ff5d4bc31df14");

            migrationBuilder.AlterTable(
                name: "assignmentinstance",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", 2)
                .OldAnnotation("Altinn:ActivityLogVersion", "84f9c528efda68dc");

            migrationBuilder.AlterTable(
                name: "assignment",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", 2)
                .OldAnnotation("Altinn:ActivityLogVersion", "08b85707557212a5");
        }
    }
}

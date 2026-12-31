using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Altinn.AccessMgmt.PersistenceEF.Migrations
{
    /// <inheritdoc />
    public partial class ActivityLogDropObjectNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The triggers are re-emitted first, so their functions no longer write the name columns
            // before the columns are dropped. Role, package and resource names are looked up when the
            // log is read; the snapshots stored so far are dropped with the columns and not restored by Down.
            migrationBuilder.AlterTable(
                name: "requestassignmentresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "b9032241d5775e27")
                .OldAnnotation("Altinn:ActivityLogVersion", "48728873f48bbf50");

            migrationBuilder.AlterTable(
                name: "requestassignmentpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "a867d9fc153c5566")
                .OldAnnotation("Altinn:ActivityLogVersion", "10c526522c26dbd6");

            migrationBuilder.AlterTable(
                name: "requestassignment",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "6511c51c9d71f812")
                .OldAnnotation("Altinn:ActivityLogVersion", "568bdeb7abf7c85d");

            migrationBuilder.AlterTable(
                name: "delegationresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "8c8f9ef8b0c0f6e4")
                .OldAnnotation("Altinn:ActivityLogVersion", "31882f87fe7ecbf3");

            migrationBuilder.AlterTable(
                name: "delegationpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "bd06f0106119d0ab")
                .OldAnnotation("Altinn:ActivityLogVersion", "fc45ca6427fb12ad");

            migrationBuilder.AlterTable(
                name: "delegation",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "16796295c559ae95")
                .OldAnnotation("Altinn:ActivityLogVersion", "74bcd0018bdd2ab0");

            migrationBuilder.AlterTable(
                name: "assignmentresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "7c7052cdc55d0e54")
                .OldAnnotation("Altinn:ActivityLogVersion", "6377108fc0126eeb");

            migrationBuilder.AlterTable(
                name: "assignmentpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "ce05cd276029996b")
                .OldAnnotation("Altinn:ActivityLogVersion", "921ff5d4bc31df14");

            migrationBuilder.AlterTable(
                name: "assignmentinstance",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "a0c6b679c5ab8f79")
                .OldAnnotation("Altinn:ActivityLogVersion", "0ec988feb21e4fbd");

            migrationBuilder.AlterTable(
                name: "assignment",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "9e1088ba55b4fecb")
                .OldAnnotation("Altinn:ActivityLogVersion", "08b85707557212a5");

            migrationBuilder.DropColumn(
                name: "packagename",
                schema: "dbo",
                table: "activitylog");

            migrationBuilder.DropColumn(
                name: "resourcename",
                schema: "dbo",
                table: "activitylog");

            migrationBuilder.DropColumn(
                name: "rolename",
                schema: "dbo",
                table: "activitylog");

            migrationBuilder.DropColumn(
                name: "viarolename",
                schema: "dbo",
                table: "activitylog");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterTable(
                name: "requestassignmentresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "48728873f48bbf50")
                .OldAnnotation("Altinn:ActivityLogVersion", "b9032241d5775e27");

            migrationBuilder.AlterTable(
                name: "requestassignmentpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "10c526522c26dbd6")
                .OldAnnotation("Altinn:ActivityLogVersion", "a867d9fc153c5566");

            migrationBuilder.AlterTable(
                name: "requestassignment",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "568bdeb7abf7c85d")
                .OldAnnotation("Altinn:ActivityLogVersion", "6511c51c9d71f812");

            migrationBuilder.AlterTable(
                name: "delegationresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "31882f87fe7ecbf3")
                .OldAnnotation("Altinn:ActivityLogVersion", "8c8f9ef8b0c0f6e4");

            migrationBuilder.AlterTable(
                name: "delegationpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "fc45ca6427fb12ad")
                .OldAnnotation("Altinn:ActivityLogVersion", "bd06f0106119d0ab");

            migrationBuilder.AlterTable(
                name: "delegation",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "74bcd0018bdd2ab0")
                .OldAnnotation("Altinn:ActivityLogVersion", "16796295c559ae95");

            migrationBuilder.AlterTable(
                name: "assignmentresource",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "6377108fc0126eeb")
                .OldAnnotation("Altinn:ActivityLogVersion", "7c7052cdc55d0e54");

            migrationBuilder.AlterTable(
                name: "assignmentpackage",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "921ff5d4bc31df14")
                .OldAnnotation("Altinn:ActivityLogVersion", "ce05cd276029996b");

            migrationBuilder.AlterTable(
                name: "assignmentinstance",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "0ec988feb21e4fbd")
                .OldAnnotation("Altinn:ActivityLogVersion", "a0c6b679c5ab8f79");

            migrationBuilder.AlterTable(
                name: "assignment",
                schema: "dbo")
                .Annotation("Altinn:ActivityLogVersion", "08b85707557212a5")
                .OldAnnotation("Altinn:ActivityLogVersion", "9e1088ba55b4fecb");

            migrationBuilder.AddColumn<string>(
                name: "packagename",
                schema: "dbo",
                table: "activitylog",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "resourcename",
                schema: "dbo",
                table: "activitylog",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rolename",
                schema: "dbo",
                table: "activitylog",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "viarolename",
                schema: "dbo",
                table: "activitylog",
                type: "text",
                nullable: true);
        }
    }
}

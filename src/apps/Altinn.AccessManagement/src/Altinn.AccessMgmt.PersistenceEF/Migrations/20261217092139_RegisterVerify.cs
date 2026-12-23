using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Altinn.AccessMgmt.PersistenceEF.Migrations
{
    /// <inheritdoc />
    public partial class RegisterVerify : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "registerverifyfinding",
                schema: "dbo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    entityid = table.Column<Guid>(type: "uuid", nullable: false),
                    orgno = table.Column<string>(type: "text", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    key = table.Column<string>(type: "text", nullable: false),
                    details = table.Column<string>(type: "text", nullable: false),
                    registeredat = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    verifiedat = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    verifiedby = table.Column<string>(type: "text", nullable: true),
                    verifiedcomment = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_registerverifyfinding", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "registerverifystatus",
                schema: "dbo",
                columns: table => new
                {
                    entityid = table.Column<Guid>(type: "uuid", nullable: false),
                    orgno = table.Column<string>(type: "text", nullable: false),
                    checkedat = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    registerok = table.Column<bool>(type: "boolean", nullable: true),
                    registercheckedat = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    registerdetails = table.Column<string>(type: "text", nullable: true),
                    brregok = table.Column<bool>(type: "boolean", nullable: true),
                    brregcheckedat = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    brregdetails = table.Column<string>(type: "text", nullable: true),
                    manuallyverified = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    manuallyverifiedat = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    manuallyverifiedby = table.Column<string>(type: "text", nullable: true),
                    manualcomment = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_registerverifystatus", x => x.entityid);
                });

            migrationBuilder.CreateIndex(
                name: "ix_registerverifyfinding_entityid_type_key",
                schema: "dbo",
                table: "registerverifyfinding",
                columns: new[] { "entityid", "type", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_registerverifyfinding_orgno",
                schema: "dbo",
                table: "registerverifyfinding",
                column: "orgno");

            migrationBuilder.CreateIndex(
                name: "ix_registerverifystatus_orgno",
                schema: "dbo",
                table: "registerverifystatus",
                column: "orgno");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "registerverifyfinding",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "registerverifystatus",
                schema: "dbo");
        }
    }
}

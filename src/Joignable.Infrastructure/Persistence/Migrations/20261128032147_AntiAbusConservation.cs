using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Joignable.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AntiAbusConservation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Purge des journaux (JOI-044) : seul le rôle de maintenance peut supprimer, et seulement dans les journaux.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'joignable_maintenance') THEN
                    GRANT USAGE ON SCHEMA public TO joignable_maintenance;
                    GRANT SELECT, DELETE ON "AccessLog", "AdminAuditLog" TO joignable_maintenance;
                  END IF;
                END
                $$;
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "SubjectUserId",
                table: "Reports",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AuditCheckpoints",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Journal = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    LastId = table.Column<long>(type: "bigint", nullable: false),
                    RowHash = table.Column<byte[]>(type: "bytea", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditCheckpoints", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Reports_SubjectUserId_Status",
                table: "Reports",
                columns: new[] { "SubjectUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditCheckpoints_Journal_LastId",
                table: "AuditCheckpoints",
                columns: new[] { "Journal", "LastId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditCheckpoints");

            migrationBuilder.DropIndex(
                name: "IX_Reports_SubjectUserId_Status",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "SubjectUserId",
                table: "Reports");
        }
    }
}

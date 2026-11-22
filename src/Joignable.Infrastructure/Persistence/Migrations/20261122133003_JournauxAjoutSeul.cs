using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Joignable.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class JournauxAjoutSeul : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccessLog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequesterId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "text", nullable: false),
                    IpHash = table.Column<byte[]>(type: "bytea", nullable: true),
                    DeviceHash = table.Column<byte[]>(type: "bytea", nullable: true),
                    PrevHash = table.Column<byte[]>(type: "bytea", nullable: false),
                    RowHash = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessLog", x => x.Id);
                    table.CheckConstraint("CK_AccessLog_Action", "\"Action\" IN ('RevealOne', 'RevealNext', 'Relay')");
                });

            migrationBuilder.CreateTable(
                name: "AdminAuditLog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AdminId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TargetKind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TargetId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PrevHash = table.Column<byte[]>(type: "bytea", nullable: false),
                    RowHash = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminAuditLog", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccessLog_ProfileId_At",
                table: "AccessLog",
                columns: new[] { "ProfileId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_AccessLog_RequesterId_At",
                table: "AccessLog",
                columns: new[] { "RequesterId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_AccessLog_RequestId",
                table: "AccessLog",
                column: "RequestId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditLog_AdminId_At",
                table: "AdminAuditLog",
                columns: new[] { "AdminId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditLog_TargetKind_TargetId",
                table: "AdminAuditLog",
                columns: new[] { "TargetKind", "TargetId" });

            // Ajout seul (spécifications §8) : le rôle de l’application garde SELECT et INSERT
            // (droits par défaut de deploy/postgres/init/01-roles.sh) et perd tout le reste.
            // Le rôle n’existe pas dans toutes les bases (tests sans rôles) : on vérifie d’abord.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'joignable_app') THEN
                    REVOKE UPDATE, DELETE, TRUNCATE ON "AccessLog", "AdminAuditLog" FROM joignable_app;
                  END IF;
                END
                $$;
                """);
            migrationBuilder.Sql("""REVOKE ALL ON "AccessLog", "AdminAuditLog" FROM PUBLIC;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccessLog");

            migrationBuilder.DropTable(
                name: "AdminAuditLog");
        }
    }
}

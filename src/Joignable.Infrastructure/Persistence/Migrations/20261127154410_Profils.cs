using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Joignable.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Profils : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Profiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FirstName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    LastName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    City = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    FirstNameNormalized = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    LastNameNormalized = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CityNormalized = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    PublicToken = table.Column<string>(type: "character varying(43)", maxLength: 43, nullable: false),
                    ShortCode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    ShowFirstName = table.Column<bool>(type: "boolean", nullable: false),
                    AllowEmergencyDirect = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Profiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Profiles_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Profiles_LastNameNormalized_FirstNameNormalized_CityNormali~",
                table: "Profiles",
                columns: new[] { "LastNameNormalized", "FirstNameNormalized", "CityNormalized" });

            migrationBuilder.CreateIndex(
                name: "IX_Profiles_PublicToken",
                table: "Profiles",
                column: "PublicToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Profiles_ShortCode",
                table: "Profiles",
                column: "ShortCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Profiles_UserId",
                table: "Profiles",
                column: "UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Profiles");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Upstair.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddIsAdminAndSeedAdmin : Migration
    {
        private const string AdminEmail = "admin@gmial.com";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsAdmin",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            var adminHash = BCrypt.Net.BCrypt.HashPassword("admin@123");
            var escapedHash = adminHash.Replace("'", "''");

            migrationBuilder.Sql($"""
                INSERT INTO "Users" ("Id", "Name", "Email", "PasswordHash", "Hobby", "DateOfBirth", "Gender", "IsActive", "IsAdmin", "CreatedAt", "UpdatedAt")
                VALUES (
                    'a1111111-1111-4111-8111-111111111111',
                    'Administrator',
                    '{AdminEmail}',
                    '{escapedHash}',
                    NULL,
                    NULL,
                    NULL,
                    TRUE,
                    TRUE,
                    NOW(),
                    NULL
                )
                ON CONFLICT ("Email") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""DELETE FROM "Users" WHERE "Email" = '{AdminEmail}';""");

            migrationBuilder.DropColumn(
                name: "IsAdmin",
                table: "Users");
        }
    }
}

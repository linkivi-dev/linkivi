using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Google.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleSheets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "kind",
                schema: "google",
                table: "files",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Slides");

            migrationBuilder.AddColumn<List<int>>(
                name: "tab_ids",
                schema: "google",
                table: "files",
                type: "integer[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<List<string>>(
                name: "tab_names",
                schema: "google",
                table: "files",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.CreateTable(
                name: "tables",
                schema: "google",
                columns: table => new
                {
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    file_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    cells = table.Column<string>(type: "jsonb", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    problem = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tables", x => new { x.organization_id, x.key });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tables",
                schema: "google");

            migrationBuilder.DropColumn(
                name: "kind",
                schema: "google",
                table: "files");

            migrationBuilder.DropColumn(
                name: "tab_ids",
                schema: "google",
                table: "files");

            migrationBuilder.DropColumn(
                name: "tab_names",
                schema: "google",
                table: "files");
        }
    }
}

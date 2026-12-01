using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Media.Migrations
{
    /// <inheritdoc />
    public partial class AddVideos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "duration",
                schema: "media",
                table: "items",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "has_sound",
                schema: "media",
                table: "items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "progress",
                schema: "media",
                table: "items",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "source_format",
                schema: "media",
                table: "items",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "source_size",
                schema: "media",
                table: "items",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "state",
                schema: "media",
                table: "items",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Ready");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "duration",
                schema: "media",
                table: "items");

            migrationBuilder.DropColumn(
                name: "has_sound",
                schema: "media",
                table: "items");

            migrationBuilder.DropColumn(
                name: "progress",
                schema: "media",
                table: "items");

            migrationBuilder.DropColumn(
                name: "source_format",
                schema: "media",
                table: "items");

            migrationBuilder.DropColumn(
                name: "source_size",
                schema: "media",
                table: "items");

            migrationBuilder.DropColumn(
                name: "state",
                schema: "media",
                table: "items");
        }
    }
}

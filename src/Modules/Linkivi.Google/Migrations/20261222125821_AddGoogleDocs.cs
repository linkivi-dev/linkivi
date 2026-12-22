using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Google.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleDocs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "kind",
                schema: "google",
                table: "copies",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Slides");

            migrationBuilder.AddColumn<string>(
                name: "shapes",
                schema: "google",
                table: "copies",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "kind",
                schema: "google",
                table: "copies");

            migrationBuilder.DropColumn(
                name: "shapes",
                schema: "google",
                table: "copies");
        }
    }
}

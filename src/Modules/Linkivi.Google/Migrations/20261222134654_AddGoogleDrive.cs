using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Google.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleDrive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "form",
                schema: "google",
                table: "files",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "seconds",
                schema: "google",
                table: "copies",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "form",
                schema: "google",
                table: "files");

            migrationBuilder.DropColumn(
                name: "seconds",
                schema: "google",
                table: "copies");
        }
    }
}

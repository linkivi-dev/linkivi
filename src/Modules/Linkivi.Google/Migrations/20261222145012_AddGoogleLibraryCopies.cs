using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Google.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleLibraryCopies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "removed",
                schema: "google",
                table: "files",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "to_library",
                schema: "google",
                table: "copies",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_copies_one_to_library",
                schema: "google",
                table: "copies",
                columns: new[] { "organization_id", "file_id" },
                unique: true,
                filter: "to_library AND state IN ('Waiting', 'Running')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_copies_one_to_library",
                schema: "google",
                table: "copies");

            migrationBuilder.DropColumn(
                name: "removed",
                schema: "google",
                table: "files");

            migrationBuilder.DropColumn(
                name: "to_library",
                schema: "google",
                table: "copies");
        }
    }
}

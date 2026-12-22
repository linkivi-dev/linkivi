using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Google.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleCopyClosed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The copies made before the panel existed are not shown in it.
            migrationBuilder.AddColumn<bool>(
                name: "closed",
                schema: "google",
                table: "copies",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "closed",
                schema: "google",
                table: "copies");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Canva.Migrations
{
    /// <inheritdoc />
    public partial class AddCanvaCopyToLibrary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "to_library",
                schema: "canva",
                table: "exports",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "to_library",
                schema: "canva",
                table: "exports");
        }
    }
}

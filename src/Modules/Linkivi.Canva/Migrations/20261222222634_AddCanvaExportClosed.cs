using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Canva.Migrations
{
    /// <inheritdoc />
    public partial class AddCanvaExportClosed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The copies made before the panel existed are not shown in it.
            migrationBuilder.AddColumn<bool>(
                name: "closed",
                schema: "canva",
                table: "exports",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "closed",
                schema: "canva",
                table: "exports");
        }
    }
}

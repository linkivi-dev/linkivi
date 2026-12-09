using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class SceneFixedComposition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "fixed_composition1",
                schema: "screens",
                table: "scenes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "fixed_composition2",
                schema: "screens",
                table: "scenes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "fixed_composition3",
                schema: "screens",
                table: "scenes",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "fixed_composition1",
                schema: "screens",
                table: "scenes");

            migrationBuilder.DropColumn(
                name: "fixed_composition2",
                schema: "screens",
                table: "scenes");

            migrationBuilder.DropColumn(
                name: "fixed_composition3",
                schema: "screens",
                table: "scenes");
        }
    }
}

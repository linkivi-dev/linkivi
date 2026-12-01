using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class ScreenFormat : Migration
    {
        /// <summary>The screens already there stay landscape.</summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "orientation",
                schema: "screens",
                table: "screens",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Landscape");

            migrationBuilder.AddColumn<string>(
                name: "rotation",
                schema: "screens",
                table: "screens",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Clockwise");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "orientation",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "rotation",
                schema: "screens",
                table: "screens");
        }
    }
}

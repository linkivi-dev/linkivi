using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class AddScreenMirror : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "mirror_x",
                schema: "screens",
                table: "screens",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "mirror_y",
                schema: "screens",
                table: "screens",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "published_mirror_x",
                schema: "screens",
                table: "screens",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "published_mirror_y",
                schema: "screens",
                table: "screens",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "mirror_x",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "mirror_y",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "published_mirror_x",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "published_mirror_y",
                schema: "screens",
                table: "screens");
        }
    }
}

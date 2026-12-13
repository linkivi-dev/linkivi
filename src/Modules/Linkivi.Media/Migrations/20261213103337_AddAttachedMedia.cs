using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Media.Migrations
{
    /// <inheritdoc />
    public partial class AddAttachedMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "attached",
                schema: "media",
                table: "items",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "attached",
                schema: "media",
                table: "items");
        }
    }
}

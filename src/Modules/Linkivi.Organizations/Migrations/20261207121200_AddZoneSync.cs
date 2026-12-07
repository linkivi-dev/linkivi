using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Organizations.Migrations
{
    /// <inheritdoc />
    public partial class AddZoneSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "sync_screens",
                schema: "organizations",
                table: "zones",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sync_screens",
                schema: "organizations",
                table: "zones");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class AddPairingDevice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "device",
                schema: "screens",
                table: "pairing_requests",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "height",
                schema: "screens",
                table: "pairing_requests",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "width",
                schema: "screens",
                table: "pairing_requests",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "device",
                schema: "screens",
                table: "pairing_requests");

            migrationBuilder.DropColumn(
                name: "height",
                schema: "screens",
                table: "pairing_requests");

            migrationBuilder.DropColumn(
                name: "width",
                schema: "screens",
                table: "pairing_requests");
        }
    }
}

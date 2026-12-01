using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Accounts.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountTheme : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "theme",
                schema: "accounts",
                table: "AspNetUsers",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "system");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "theme",
                schema: "accounts",
                table: "AspNetUsers");
        }
    }
}

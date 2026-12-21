using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Integrations.Migrations
{
    /// <inheritdoc />
    public partial class AddMediaStore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "address",
                schema: "integrations",
                table: "providers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "bucket",
                schema: "integrations",
                table: "providers",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "region",
                schema: "integrations",
                table: "providers",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "address",
                schema: "integrations",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "bucket",
                schema: "integrations",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "region",
                schema: "integrations",
                table: "providers");
        }
    }
}

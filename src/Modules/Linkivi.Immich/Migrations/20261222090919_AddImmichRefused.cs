using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Immich.Migrations
{
    /// <inheritdoc />
    public partial class AddImmichRefused : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "refused",
                schema: "immich",
                table: "copies",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "refused",
                schema: "immich",
                table: "copies");
        }
    }
}

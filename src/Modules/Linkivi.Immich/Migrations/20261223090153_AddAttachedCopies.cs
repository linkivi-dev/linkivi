using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Immich.Migrations
{
    /// <inheritdoc />
    public partial class AddAttachedCopies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_library_copies_one_running",
                schema: "immich",
                table: "library_copies");

            migrationBuilder.AddColumn<bool>(
                name: "attached",
                schema: "immich",
                table: "library_copies",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_library_copies_one_running",
                schema: "immich",
                table: "library_copies",
                columns: new[] { "organization_id", "item_id", "attached" },
                unique: true,
                filter: "state IN ('Waiting', 'Running')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_library_copies_one_running",
                schema: "immich",
                table: "library_copies");

            migrationBuilder.DropColumn(
                name: "attached",
                schema: "immich",
                table: "library_copies");

            migrationBuilder.CreateIndex(
                name: "ix_library_copies_one_running",
                schema: "immich",
                table: "library_copies",
                columns: new[] { "organization_id", "item_id" },
                unique: true,
                filter: "state IN ('Waiting', 'Running')");
        }
    }
}

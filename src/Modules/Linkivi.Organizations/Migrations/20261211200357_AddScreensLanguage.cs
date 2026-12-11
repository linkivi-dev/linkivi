using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Organizations.Migrations
{
    /// <inheritdoc />
    public partial class AddScreensLanguage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The organizations made before the language of the screens show French (organisations.md, rule 4 ter).
            migrationBuilder.AddColumn<string>(
                name: "language",
                schema: "organizations",
                table: "organizations",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "fr");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "language",
                schema: "organizations",
                table: "organizations");
        }
    }
}

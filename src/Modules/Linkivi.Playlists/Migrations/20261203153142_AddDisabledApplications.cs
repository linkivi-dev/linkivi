using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Playlists.Migrations
{
    /// <inheritdoc />
    public partial class AddDisabledApplications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "disabled_applications",
                schema: "playlists",
                columns: table => new
                {
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    application = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_disabled_applications", x => new { x.organization_id, x.application });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "disabled_applications",
                schema: "playlists");
        }
    }
}

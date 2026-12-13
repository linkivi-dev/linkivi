using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Integrations.Migrations
{
    /// <inheritdoc />
    public partial class CreateIntegrations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "integrations");

            migrationBuilder.CreateTable(
                name: "events",
                schema: "integrations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    action = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_events", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "providers",
                schema: "integrations",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    client_id = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    secret = table.Column<string>(type: "text", nullable: true),
                    team_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    key_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    sign_in_on = table.Column<bool>(type: "boolean", nullable: false),
                    apps_on = table.Column<bool>(type: "boolean", nullable: false),
                    plugged_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    secret_saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    refused = table.Column<bool>(type: "boolean", nullable: false),
                    checked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_providers", x => x.key);
                });

            migrationBuilder.CreateIndex(
                name: "ix_events_provider_key_at",
                schema: "integrations",
                table: "events",
                columns: new[] { "provider_key", "at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "events",
                schema: "integrations");

            migrationBuilder.DropTable(
                name: "providers",
                schema: "integrations");
        }
    }
}

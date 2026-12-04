using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class WidgetsPerScreen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "enabled_widgets",
                schema: "screens",
                columns: table => new
                {
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_enabled_widgets", x => new { x.organization_id, x.kind });
                });

            migrationBuilder.CreateTable(
                name: "screen_widgets",
                schema: "screens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    screen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    on = table.Column<bool>(type: "boolean", nullable: false),
                    place = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    size = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    look = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    settings = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_screen_widgets", x => x.id);
                    table.ForeignKey(
                        name: "fk_screen_widgets_screens_screen_id",
                        column: x => x.screen_id,
                        principalSchema: "screens",
                        principalTable: "screens",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_screen_widgets_screen_id_kind",
                schema: "screens",
                table: "screen_widgets",
                columns: new[] { "screen_id", "kind" },
                unique: true);

            // The widgets set before go onto the screens they aimed at and were not cut on; the oldest keeps a place two of them
            // wanted, and a screen keeps one widget of each kind (applications.md, rule 32). Their kinds are turned on.
            migrationBuilder.Sql("""
                INSERT INTO screens.enabled_widgets (organization_id, kind)
                SELECT DISTINCT organization_id, kind FROM screens.widgets WHERE "on";

                WITH aimed AS (
                    SELECT w.*, s.id AS sid
                    FROM screens.widgets w
                    JOIN screens.screens s ON s.organization_id = w.organization_id
                    WHERE w."on" AND (w.all_screens OR s.zone_id = ANY (w.zone_ids))
                      AND NOT EXISTS (SELECT 1 FROM screens.widget_cuts c WHERE c.widget_id = w.id AND c.screen_id = s.id)),
                by_place AS (SELECT DISTINCT ON (sid, place) * FROM aimed ORDER BY sid, place, created_at, id),
                by_kind AS (SELECT DISTINCT ON (sid, kind) * FROM by_place ORDER BY sid, kind, created_at, id)
                INSERT INTO screens.screen_widgets (id, organization_id, screen_id, kind, "on", place, size, look, settings)
                SELECT gen_random_uuid(), organization_id, sid, kind, TRUE, place, size, look, settings FROM by_kind;
                """);

            migrationBuilder.DropTable(
                name: "widget_cuts",
                schema: "screens");

            migrationBuilder.DropTable(
                name: "widgets",
                schema: "screens");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "enabled_widgets",
                schema: "screens");

            migrationBuilder.DropTable(
                name: "screen_widgets",
                schema: "screens");

            migrationBuilder.CreateTable(
                name: "widgets",
                schema: "screens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    all_screens = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    look = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    on = table.Column<bool>(type: "boolean", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    place = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    settings = table.Column<string>(type: "text", nullable: false),
                    size = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    zone_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_widgets", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "widget_cuts",
                schema: "screens",
                columns: table => new
                {
                    widget_id = table.Column<Guid>(type: "uuid", nullable: false),
                    screen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_widget_cuts", x => new { x.widget_id, x.screen_id });
                    table.ForeignKey(
                        name: "fk_widget_cuts_screens_screen_id",
                        column: x => x.screen_id,
                        principalSchema: "screens",
                        principalTable: "screens",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_widget_cuts_widgets_widget_id",
                        column: x => x.widget_id,
                        principalSchema: "screens",
                        principalTable: "widgets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_widget_cuts_screen_id",
                schema: "screens",
                table: "widget_cuts",
                column: "screen_id");

            migrationBuilder.CreateIndex(
                name: "ix_widgets_organization_id_created_at",
                schema: "screens",
                table: "widgets",
                columns: new[] { "organization_id", "created_at" });
        }
    }
}

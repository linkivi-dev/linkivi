using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class AddWidgets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "published_widgets",
                schema: "screens",
                table: "screens",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "widgets",
                schema: "screens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    place = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    size = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    look = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    on = table.Column<bool>(type: "boolean", nullable: false),
                    all_screens = table.Column<bool>(type: "boolean", nullable: false),
                    zone_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    settings = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "widget_cuts",
                schema: "screens");

            migrationBuilder.DropTable(
                name: "widgets",
                schema: "screens");

            migrationBuilder.DropColumn(
                name: "published_widgets",
                schema: "screens",
                table: "screens");
        }
    }
}

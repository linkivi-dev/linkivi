using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class AddScenes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "published_scene_id",
                schema: "screens",
                table: "screens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "published_scenes",
                schema: "screens",
                table: "screens",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "scene_id",
                schema: "screens",
                table: "screens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "screen_id",
                schema: "screens",
                table: "screen_widgets",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "scene_id",
                schema: "screens",
                table: "screen_widgets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "scene_id",
                schema: "screens",
                table: "schedules",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "scenes",
                schema: "screens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    orientation = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    layout = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    part1 = table.Column<Guid>(type: "uuid", nullable: true),
                    part2 = table.Column<Guid>(type: "uuid", nullable: true),
                    part3 = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scenes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_screens_organization_id_scene_id",
                schema: "screens",
                table: "screens",
                columns: new[] { "organization_id", "scene_id" });

            migrationBuilder.CreateIndex(
                name: "ix_screen_widgets_scene_id_kind",
                schema: "screens",
                table: "screen_widgets",
                columns: new[] { "scene_id", "kind" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_screen_widgets_holder",
                schema: "screens",
                table: "screen_widgets",
                sql: "(screen_id IS NULL) <> (scene_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_scenes_organization_id_name",
                schema: "screens",
                table: "scenes",
                columns: new[] { "organization_id", "name" });

            migrationBuilder.AddForeignKey(
                name: "fk_screen_widgets_scenes_scene_id",
                schema: "screens",
                table: "screen_widgets",
                column: "scene_id",
                principalSchema: "screens",
                principalTable: "scenes",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_screen_widgets_scenes_scene_id",
                schema: "screens",
                table: "screen_widgets");

            migrationBuilder.DropTable(
                name: "scenes",
                schema: "screens");

            migrationBuilder.DropIndex(
                name: "ix_screens_organization_id_scene_id",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropIndex(
                name: "ix_screen_widgets_scene_id_kind",
                schema: "screens",
                table: "screen_widgets");

            migrationBuilder.DropCheckConstraint(
                name: "ck_screen_widgets_holder",
                schema: "screens",
                table: "screen_widgets");

            migrationBuilder.DropColumn(
                name: "published_scene_id",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "published_scenes",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "scene_id",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "scene_id",
                schema: "screens",
                table: "screen_widgets");

            migrationBuilder.DropColumn(
                name: "scene_id",
                schema: "screens",
                table: "schedules");

            migrationBuilder.AlterColumn<Guid>(
                name: "screen_id",
                schema: "screens",
                table: "screen_widgets",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}

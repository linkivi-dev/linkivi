using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class SceneFixedMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "fixed1",
                schema: "screens",
                table: "scenes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "fixed2",
                schema: "screens",
                table: "scenes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "fixed3",
                schema: "screens",
                table: "scenes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "fixed_video1",
                schema: "screens",
                table: "scenes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "fixed_video2",
                schema: "screens",
                table: "scenes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "fixed_video3",
                schema: "screens",
                table: "scenes",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "fixed1",
                schema: "screens",
                table: "scenes");

            migrationBuilder.DropColumn(
                name: "fixed2",
                schema: "screens",
                table: "scenes");

            migrationBuilder.DropColumn(
                name: "fixed3",
                schema: "screens",
                table: "scenes");

            migrationBuilder.DropColumn(
                name: "fixed_video1",
                schema: "screens",
                table: "scenes");

            migrationBuilder.DropColumn(
                name: "fixed_video2",
                schema: "screens",
                table: "scenes");

            migrationBuilder.DropColumn(
                name: "fixed_video3",
                schema: "screens",
                table: "scenes");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class ScreenPublication : Migration
    {
        /// <summary>What each screen shows today becomes its published state: nothing waits for « Publier » after the update.</summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "published_name",
                schema: "screens",
                table: "screens",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "published_orientation",
                schema: "screens",
                table: "screens",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "published_playlist_id",
                schema: "screens",
                table: "screens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "published_rotation",
                schema: "screens",
                table: "screens",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                "UPDATE screens.screens SET published_name = name, published_playlist_id = playlist_id, "
                + "published_orientation = orientation, published_rotation = rotation;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "published_name",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "published_orientation",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "published_playlist_id",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "published_rotation",
                schema: "screens",
                table: "screens");
        }
    }
}

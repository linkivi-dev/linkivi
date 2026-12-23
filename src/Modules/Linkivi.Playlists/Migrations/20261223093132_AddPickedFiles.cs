using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Playlists.Migrations
{
    /// <inheritdoc />
    public partial class AddPickedFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "copied_revision",
                schema: "playlists",
                table: "playlists",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long[]>(
                name: "copied_versions",
                schema: "playlists",
                table: "playlists",
                type: "bigint[]",
                nullable: false,
                defaultValue: new long[0]);

            migrationBuilder.CreateTable(
                name: "picked_files",
                schema: "playlists",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    file_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: false),
                    video = table.Column<bool>(type: "boolean", nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    media_id = table.Column<Guid>(type: "uuid", nullable: true),
                    next_media_id = table.Column<Guid>(type: "uuid", nullable: true),
                    copy_id = table.Column<Guid>(type: "uuid", nullable: true),
                    copied_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    source_updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    copied_version = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    left = table.Column<bool>(type: "boolean", nullable: false),
                    problem = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    requested_by = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_picked_files", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_picked_files_organization_id_source_file_id_video_page",
                schema: "playlists",
                table: "picked_files",
                columns: new[] { "organization_id", "source", "file_id", "video", "page" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "picked_files",
                schema: "playlists");

            migrationBuilder.DropColumn(
                name: "copied_revision",
                schema: "playlists",
                table: "playlists");

            migrationBuilder.DropColumn(
                name: "copied_versions",
                schema: "playlists",
                table: "playlists");
        }
    }
}

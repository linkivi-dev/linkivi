using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Playlists.Migrations
{
    /// <inheritdoc />
    public partial class LibraryOfCompositions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "compositions",
                schema: "playlists",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    document = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_compositions", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_compositions_organization_id_updated_at",
                schema: "playlists",
                table: "compositions",
                columns: new[] { "organization_id", "updated_at" });

            // The compositions made in the lists join the library under the same id; the draft keeps only the reference (rule 1 septies).
            migrationBuilder.Sql("""
                INSERT INTO playlists.compositions (id, organization_id, name, document, created_at, created_by, updated_at)
                SELECT i.id, i.organization_id, left(coalesce(nullif(i.settings->>'name', ''), 'Composition'), 60), coalesce(i.settings->'doc', '{}'::jsonb),
                       p.updated_at, p.created_by, p.updated_at
                FROM playlists.items i JOIN playlists.playlists p ON p.id = i.playlist_id
                WHERE i.application = 'composition' AND i.settings->>'compositionId' IS NULL;
                UPDATE playlists.items SET settings = jsonb_build_object('compositionId', id)
                WHERE application = 'composition' AND settings->>'compositionId' IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "compositions",
                schema: "playlists");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class CreateScreens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "screens");

            migrationBuilder.CreateTable(
                name: "pairing_requests",
                schema: "screens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    secret_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pairing_requests", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "screens",
                schema: "screens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    zone_id = table.Column<Guid>(type: "uuid", nullable: false),
                    playlist_id = table.Column<Guid>(type: "uuid", nullable: true),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    paired_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    paired_by = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_screens", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "contacts",
                schema: "screens",
                columns: table => new
                {
                    screen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    player_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    player_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    confirmed_revision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contacts", x => x.screen_id);
                    table.ForeignKey(
                        name: "fk_contacts_screens_screen_id",
                        column: x => x.screen_id,
                        principalSchema: "screens",
                        principalTable: "screens",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_pairing_requests_code",
                schema: "screens",
                table: "pairing_requests",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_pairing_requests_secret_hash",
                schema: "screens",
                table: "pairing_requests",
                column: "secret_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_screens_organization_id_playlist_id",
                schema: "screens",
                table: "screens",
                columns: new[] { "organization_id", "playlist_id" });

            migrationBuilder.CreateIndex(
                name: "ix_screens_token_hash",
                schema: "screens",
                table: "screens",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "contacts",
                schema: "screens");

            migrationBuilder.DropTable(
                name: "pairing_requests",
                schema: "screens");

            migrationBuilder.DropTable(
                name: "screens",
                schema: "screens");
        }
    }
}

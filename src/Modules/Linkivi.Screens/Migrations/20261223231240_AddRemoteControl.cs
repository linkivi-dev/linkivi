using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class AddRemoteControl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "published_at",
                schema: "screens",
                table: "screens",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "sleep_by",
                schema: "screens",
                table: "screens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "sleep_since",
                schema: "screens",
                table: "screens",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "sleep_until",
                schema: "screens",
                table: "screens",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "screen_commands",
                schema: "screens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    screen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    state = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    asked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    asked_by = table.Column<Guid>(type: "uuid", nullable: false),
                    undo = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_screen_commands", x => x.id);
                    table.ForeignKey(
                        name: "fk_screen_commands_screens_screen_id",
                        column: x => x.screen_id,
                        principalSchema: "screens",
                        principalTable: "screens",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_screen_commands_organization_id",
                schema: "screens",
                table: "screen_commands",
                column: "organization_id",
                filter: "state = 'Sent'");

            migrationBuilder.CreateIndex(
                name: "ix_screen_commands_screen_id_asked_at",
                schema: "screens",
                table: "screen_commands",
                columns: new[] { "screen_id", "asked_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "screen_commands",
                schema: "screens");

            migrationBuilder.DropColumn(
                name: "published_at",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "sleep_by",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "sleep_since",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "sleep_until",
                schema: "screens",
                table: "screens");
        }
    }
}

using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class ScheduledPublications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "scheduled_publication_id",
                schema: "screens",
                table: "screens",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "scheduled_publications",
                schema: "screens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    state = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    screen_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    failure = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    outside = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scheduled_publications", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_screens_scheduled_publication_id",
                schema: "screens",
                table: "screens",
                column: "scheduled_publication_id");

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_publications_state_at",
                schema: "screens",
                table: "scheduled_publications",
                columns: new[] { "state", "at" });

            migrationBuilder.AddForeignKey(
                name: "fk_screens_publications_scheduled_publication_id",
                schema: "screens",
                table: "screens",
                column: "scheduled_publication_id",
                principalSchema: "screens",
                principalTable: "scheduled_publications",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_screens_publications_scheduled_publication_id",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropTable(
                name: "scheduled_publications",
                schema: "screens");

            migrationBuilder.DropIndex(
                name: "ix_screens_scheduled_publication_id",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "scheduled_publication_id",
                schema: "screens",
                table: "screens");
        }
    }
}

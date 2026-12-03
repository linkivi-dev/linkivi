using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Screens.Migrations
{
    /// <inheritdoc />
    public partial class AddSleep : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "awake_until",
                schema: "screens",
                table: "screens",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "playlist_id",
                schema: "screens",
                table: "schedules",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "kind",
                schema: "screens",
                table: "schedules",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "List");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "awake_until",
                schema: "screens",
                table: "screens");

            migrationBuilder.DropColumn(
                name: "kind",
                schema: "screens",
                table: "schedules");

            migrationBuilder.AlterColumn<Guid>(
                name: "playlist_id",
                schema: "screens",
                table: "schedules",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}

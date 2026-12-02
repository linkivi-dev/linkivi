using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Media.Migrations
{
    /// <inheritdoc />
    public partial class RetouchedImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "original_id",
                schema: "media",
                table: "items",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "replaced_by_id",
                schema: "media",
                table: "items",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "original_id",
                schema: "media",
                table: "items");

            migrationBuilder.DropColumn(
                name: "replaced_by_id",
                schema: "media",
                table: "items");
        }
    }
}

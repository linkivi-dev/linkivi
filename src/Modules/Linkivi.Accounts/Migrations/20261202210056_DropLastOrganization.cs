using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Accounts.Migrations
{
    /// <inheritdoc />
    public partial class DropLastOrganization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_organization_id",
                schema: "accounts",
                table: "AspNetUsers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "last_organization_id",
                schema: "accounts",
                table: "AspNetUsers",
                type: "uuid",
                nullable: true);
        }
    }
}

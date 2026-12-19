using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Integrations.Migrations
{
    /// <inheritdoc />
    public partial class AddStripeKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "account_name",
                schema: "integrations",
                table: "providers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_notice_at",
                schema: "integrations",
                table: "providers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "live",
                schema: "integrations",
                table: "providers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "portal_id",
                schema: "integrations",
                table: "providers",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "signing_secret",
                schema: "integrations",
                table: "providers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "webhook_created_at",
                schema: "integrations",
                table: "providers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "webhook_id",
                schema: "integrations",
                table: "providers",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "account_name",
                schema: "integrations",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "last_notice_at",
                schema: "integrations",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "live",
                schema: "integrations",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "portal_id",
                schema: "integrations",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "signing_secret",
                schema: "integrations",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "webhook_created_at",
                schema: "integrations",
                table: "providers");

            migrationBuilder.DropColumn(
                name: "webhook_id",
                schema: "integrations",
                table: "providers");
        }
    }
}

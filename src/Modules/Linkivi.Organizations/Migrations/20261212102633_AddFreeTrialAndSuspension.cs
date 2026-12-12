using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Organizations.Migrations
{
    /// <inheritdoc />
    public partial class AddFreeTrialAndSuspension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "free_ends_at",
                schema: "organizations",
                table: "organizations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "reminders_sent",
                schema: "organizations",
                table: "organizations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "suspended_at",
                schema: "organizations",
                table: "organizations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "suspension",
                schema: "organizations",
                table: "organizations",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<string>(
                name: "suspension_reason",
                schema: "organizations",
                table: "organizations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            // Free becomes a 7-day trial (ADR 0033): the organizations already in Free get it from the day this runs.
            migrationBuilder.Sql("UPDATE organizations.organizations SET free_ends_at = now() + interval '7 days' WHERE plan = 'Free';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "free_ends_at",
                schema: "organizations",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "reminders_sent",
                schema: "organizations",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "suspended_at",
                schema: "organizations",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "suspension",
                schema: "organizations",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "suspension_reason",
                schema: "organizations",
                table: "organizations");
        }
    }
}

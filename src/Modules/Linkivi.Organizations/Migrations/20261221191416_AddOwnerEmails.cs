using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Organizations.Migrations
{
    /// <inheritdoc />
    public partial class AddOwnerEmails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "renewal_reminded_end",
                schema: "organizations",
                table: "subscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "renewal_reminders_sent",
                schema: "organizations",
                table: "subscriptions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "trial_reminded_end",
                schema: "organizations",
                table: "organizations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "trial_reminders_sent",
                schema: "organizations",
                table: "organizations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "welcomed_at",
                schema: "organizations",
                table: "organizations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("UPDATE organizations.organizations SET welcomed_at = created_at;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "renewal_reminded_end",
                schema: "organizations",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "renewal_reminders_sent",
                schema: "organizations",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "trial_reminded_end",
                schema: "organizations",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "trial_reminders_sent",
                schema: "organizations",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "welcomed_at",
                schema: "organizations",
                table: "organizations");
        }
    }
}

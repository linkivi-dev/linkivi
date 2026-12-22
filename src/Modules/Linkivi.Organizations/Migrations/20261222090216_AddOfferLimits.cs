using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Organizations.Migrations
{
    /// <inheritdoc />
    public partial class AddOfferLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "next_storage_gigabytes",
                schema: "organizations",
                table: "subscriptions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "next_storage_price",
                schema: "organizations",
                table: "subscriptions",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "storage_gigabytes",
                schema: "organizations",
                table: "subscriptions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "storage_price",
                schema: "organizations",
                table: "subscriptions",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "given_storage_gigabytes",
                schema: "organizations",
                table: "organizations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "essential_storage_gigabytes",
                schema: "organizations",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 20);

            migrationBuilder.AddColumn<int>(
                name: "essential_video_megabytes",
                schema: "organizations",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 500);

            migrationBuilder.AddColumn<int>(
                name: "essential_video_minutes",
                schema: "organizations",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.AddColumn<int>(
                name: "pro_storage_gigabytes",
                schema: "organizations",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.AddColumn<int>(
                name: "pro_video_megabytes",
                schema: "organizations",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 2048);

            migrationBuilder.AddColumn<int>(
                name: "pro_video_minutes",
                schema: "organizations",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.AddColumn<string>(
                name: "storage_product_id",
                schema: "organizations",
                table: "billing_settings",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "storage_step_gigabytes",
                schema: "organizations",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 50);

            migrationBuilder.AddColumn<decimal>(
                name: "storage_step_price",
                schema: "organizations",
                table: "billing_settings",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 10m);

            migrationBuilder.AddColumn<int>(
                name: "trial_storage_gigabytes",
                schema: "organizations",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "trial_video_megabytes",
                schema: "organizations",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 500);

            migrationBuilder.AddColumn<int>(
                name: "trial_video_minutes",
                schema: "organizations",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 5);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "next_storage_gigabytes",
                schema: "organizations",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "next_storage_price",
                schema: "organizations",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "storage_gigabytes",
                schema: "organizations",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "storage_price",
                schema: "organizations",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "given_storage_gigabytes",
                schema: "organizations",
                table: "organizations");

            migrationBuilder.DropColumn(
                name: "essential_storage_gigabytes",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "essential_video_megabytes",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "essential_video_minutes",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "pro_storage_gigabytes",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "pro_video_megabytes",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "pro_video_minutes",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "storage_product_id",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "storage_step_gigabytes",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "storage_step_price",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "trial_storage_gigabytes",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "trial_video_megabytes",
                schema: "organizations",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "trial_video_minutes",
                schema: "organizations",
                table: "billing_settings");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Integrations.Migrations
{
    /// <inheritdoc />
    public partial class AddProviders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "added_providers",
                schema: "integrations",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    protocol = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    discovery = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    authorize_address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    token_address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    profile_address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    issuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    pkce = table.Column<bool>(type: "boolean", nullable: false),
                    scopes = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    id_field = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    email_field = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    verified_field = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    name_field = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    logo_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    logo = table.Column<byte[]>(type: "bytea", nullable: true),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tested_subject = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    tested_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    tested_verified = table.Column<bool>(type: "boolean", nullable: false),
                    tested_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    trial = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_added_providers", x => x.key);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "added_providers",
                schema: "integrations");
        }
    }
}

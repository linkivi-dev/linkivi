using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Organizations.Migrations
{
    /// <inheritdoc />
    public partial class OneOrganizationPerAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // An account in several organizations keeps one (ADR 0015): the one it owns, else the latest joined.
            migrationBuilder.Sql("""
                DELETE FROM organizations.memberships m
                USING (
                    SELECT id, row_number() OVER (PARTITION BY account_id ORDER BY (role = 'Owner') DESC, created_at DESC) AS rank
                    FROM organizations.memberships
                ) ranked
                WHERE m.id = ranked.id AND ranked.rank > 1;
                """);

            migrationBuilder.DropIndex(
                name: "ix_memberships_account_id",
                schema: "organizations",
                table: "memberships");

            migrationBuilder.CreateIndex(
                name: "ix_memberships_account_id",
                schema: "organizations",
                table: "memberships",
                column: "account_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_memberships_account_id",
                schema: "organizations",
                table: "memberships");

            migrationBuilder.CreateIndex(
                name: "ix_memberships_account_id",
                schema: "organizations",
                table: "memberships",
                column: "account_id");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linkivi.Playlists.Migrations
{
    /// <inheritdoc />
    public partial class InstalledApplications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(name: "enabled_applications", schema: "playlists", newName: "installed_applications", newSchema: "playlists");
            migrationBuilder.Sql("ALTER TABLE playlists.installed_applications RENAME CONSTRAINT pk_enabled_applications TO pk_installed_applications;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE playlists.installed_applications RENAME CONSTRAINT pk_installed_applications TO pk_enabled_applications;");
            migrationBuilder.RenameTable(name: "installed_applications", schema: "playlists", newName: "enabled_applications", newSchema: "playlists");
        }
    }
}

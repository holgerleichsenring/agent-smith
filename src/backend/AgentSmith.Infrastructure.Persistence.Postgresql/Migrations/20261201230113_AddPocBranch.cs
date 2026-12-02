using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class AddPocBranch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Branch",
                table: "Pocs",
                type: "text",
                nullable: false,
                defaultValue: "");

            // 2026-12-01-9351a: every existing PoC keeps the branch it already lives on, poc/<target>/<project>/<key>;
            // only PoCs created from now on get poc/<target>/<key>. Their folders are stored already and stay as they are.
            migrationBuilder.Sql("UPDATE \"Pocs\" SET \"Branch\" = 'poc/' || \"Target\" || '/' || \"Project\" || '/' || \"Name\";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Branch",
                table: "Pocs");
        }
    }
}

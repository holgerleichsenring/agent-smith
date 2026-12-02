using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class AddPocRevisionScanTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CodeScanMs",
                table: "PocRevisions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CodeScannedAtTicks",
                table: "PocRevisions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ImageScannedAtTicks",
                table: "PocRevisions",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CodeScanMs",
                table: "PocRevisions");

            migrationBuilder.DropColumn(
                name: "CodeScannedAtTicks",
                table: "PocRevisions");

            migrationBuilder.DropColumn(
                name: "ImageScannedAtTicks",
                table: "PocRevisions");
        }
    }
}

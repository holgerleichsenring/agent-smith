using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectSecrets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ProjectEntityId",
                table: "StoredSecrets",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StoredSecrets_ProjectEntityId",
                table: "StoredSecrets",
                column: "ProjectEntityId");

            migrationBuilder.AddForeignKey(
                name: "FK_StoredSecrets_ConfigEntities_ProjectEntityId",
                table: "StoredSecrets",
                column: "ProjectEntityId",
                principalTable: "ConfigEntities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StoredSecrets_ConfigEntities_ProjectEntityId",
                table: "StoredSecrets");

            migrationBuilder.DropIndex(
                name: "IX_StoredSecrets_ProjectEntityId",
                table: "StoredSecrets");

            migrationBuilder.DropColumn(
                name: "ProjectEntityId",
                table: "StoredSecrets");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class MovePocDeletedToUndeployed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 2026-12-02-765fb: 'deleted' is gone — such a PoC is undeployed now, holds its slot again and can be deployed
            // again or deleted for good. It takes its address back where no PoC of its target holds it; of several migrated
            // PoCs with one address, the newest (highest Id) does.
            migrationBuilder.Sql("UPDATE [Pocs] SET [State] = 'undeployed' WHERE [State] = 'deleted';");
            migrationBuilder.Sql("UPDATE p SET p.[LiveName] = p.[Address] FROM [Pocs] AS p WHERE p.[State] = 'undeployed' AND p.[LiveName] IS NULL "
                + "AND NOT EXISTS (SELECT 1 FROM [Pocs] AS h WHERE h.[Target] = p.[Target] AND h.[LiveName] = p.[Address]) "
                + "AND NOT EXISTS (SELECT 1 FROM [Pocs] AS n WHERE n.[Target] = p.[Target] AND n.[Address] = p.[Address] "
                + "AND n.[State] = 'undeployed' AND n.[LiveName] IS NULL AND n.[Id] > p.[Id]);");
            // An undeployed PoC from before keys were id-prefixed may share its key with a newer PoC that took the name after
            // the delete freed it. Its file, folder, branch and namespace are named by the key, so it gets a key of its own:
            // nothing it does later can touch the newer PoC's deployment or branch. Its old resources were removed by its delete.
            migrationBuilder.Sql("UPDATE p SET p.[Name] = CONCAT(p.[Name], '-old-', p.[Id]), p.[Branch] = CONCAT(p.[Branch], '-old-', p.[Id]), "
                + "p.[Folder] = CONCAT(p.[Folder], '-old-', p.[Id]) FROM [Pocs] AS p WHERE p.[State] = 'undeployed' AND EXISTS "
                + "(SELECT 1 FROM [Pocs] AS k WHERE k.[Target] = p.[Target] AND k.[Name] = p.[Name] AND k.[Id] > p.[Id]);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [Pocs] SET [State] = 'deleted', [LiveName] = NULL WHERE [State] = 'undeployed';");
        }
    }
}

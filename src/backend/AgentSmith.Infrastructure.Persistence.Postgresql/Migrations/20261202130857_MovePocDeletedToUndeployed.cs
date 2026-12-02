using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgentSmith.Infrastructure.Persistence.Postgresql.Migrations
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
            migrationBuilder.Sql("UPDATE \"Pocs\" SET \"State\" = 'undeployed' WHERE \"State\" = 'deleted';");
            migrationBuilder.Sql("UPDATE \"Pocs\" SET \"LiveName\" = \"Address\" WHERE \"State\" = 'undeployed' AND \"LiveName\" IS NULL "
                + "AND NOT EXISTS (SELECT 1 FROM \"Pocs\" AS h WHERE h.\"Target\" = \"Pocs\".\"Target\" AND h.\"LiveName\" = \"Pocs\".\"Address\") "
                + "AND NOT EXISTS (SELECT 1 FROM \"Pocs\" AS n WHERE n.\"Target\" = \"Pocs\".\"Target\" AND n.\"Address\" = \"Pocs\".\"Address\" "
                + "AND n.\"State\" = 'undeployed' AND n.\"LiveName\" IS NULL AND n.\"Id\" > \"Pocs\".\"Id\");");
            // An undeployed PoC from before keys were id-prefixed may share its key with a newer PoC that took the name after
            // the delete freed it. Its file, folder, branch and namespace are named by the key, so it gets a key of its own:
            // nothing it does later can touch the newer PoC's deployment or branch. Its old resources were removed by its delete.
            migrationBuilder.Sql("UPDATE \"Pocs\" SET \"Name\" = \"Name\" || '-old-' || CAST(\"Id\" AS text), \"Branch\" = \"Branch\" || '-old-' || CAST(\"Id\" AS text), "
                + "\"Folder\" = \"Folder\" || '-old-' || CAST(\"Id\" AS text) WHERE \"State\" = 'undeployed' AND EXISTS (SELECT 1 FROM \"Pocs\" AS k "
                + "WHERE k.\"Target\" = \"Pocs\".\"Target\" AND k.\"Name\" = \"Pocs\".\"Name\" AND k.\"Id\" > \"Pocs\".\"Id\");");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE \"Pocs\" SET \"State\" = 'deleted', \"LiveName\" = NULL WHERE \"State\" = 'undeployed';");
        }
    }
}

using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AgentSmith.Tests.Persistence;

/// <summary>
/// 2026-12-01-9351a: Pocs gains Branch. A PoC stored before reads the branch it already lives on,
/// poc/&lt;target&gt;/&lt;project&gt;/&lt;key&gt;, and keeps its folder — nothing of its code moves.
/// </summary>
[Collection(RelationalStoreCollection.Name)]
public sealed class PocBranchMigrationTests : IDisposable
{
    private const string MigrationBefore = "AddPocTitleAddress";
    private const string Stamp = "'2026-11-01 00:00:00+00:00'";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public PocBranchMigrationTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task AddPocBranch_AnExistingPoc_KeepsItsBranchAndFolder()
    {
        await using var db = new AgentSmithDbContext(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBefore);
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Pocs (Name, LiveName, Project, Target, Folder, Owner, OwnerName, State, "
            + "Replicas, Title, Address, CreatedAt, UpdatedAt) VALUES ('todo', 'todo', 'poc-ann', 'main', 'pocs/poc-ann/todo', 'ann-sub', "
            + $"'Ann', 'ready', 1, 'todo', 'todo', {Stamp}, {Stamp})");

        await migrator.MigrateAsync();

        var row = await db.Set<Poc>().AsNoTracking().SingleAsync();
        (row.Branch, row.Folder).Should().Be(("poc/main/poc-ann/todo", "pocs/poc-ann/todo"));
    }
}

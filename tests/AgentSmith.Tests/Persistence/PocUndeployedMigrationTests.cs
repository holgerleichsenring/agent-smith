using AgentSmith.Contracts.Pocs;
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
/// 2026-12-02-765fb: the state 'deleted' is gone. A deleted PoC becomes undeployed and takes its address back where no PoC of
/// its target holds it; of several deleted PoCs with one address, the highest Id does. A live PoC is untouched.
/// </summary>
[Collection(RelationalStoreCollection.Name)]
public sealed class PocUndeployedMigrationTests : IDisposable
{
    private const string MigrationBefore = "AddPocRevisionLiveUrl";
    private const string Stamp = "'2026-11-01 00:00:00+00:00'";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public PocUndeployedMigrationTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task MovePocDeletedToUndeployed_UndeploysDeletedPocs_AndGivesAFreeAddressToTheNewestOnly()
    {
        await using var db = new AgentSmithDbContext(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBefore);
        await InsertAsync(db, 1, "old-shop", "shop", null, "deleted");
        await InsertAsync(db, 2, "new-shop", "shop", null, "deleted");
        await InsertAsync(db, 3, "lost-taken", "taken", null, "deleted");
        await InsertAsync(db, 4, "holds-taken", "taken", "taken", "ready");

        await migrator.MigrateAsync();

        var rows = await db.Set<Poc>().AsNoTracking().OrderBy(p => p.Id).Select(p => new { p.State, p.LiveName }).ToListAsync();
        rows.Select(r => (r.State, r.LiveName)).Should().Equal(
            (PocStates.Undeployed, null), (PocStates.Undeployed, "shop"), (PocStates.Undeployed, null), (PocStates.Ready, "taken"));
    }

    [Fact]
    public async Task MovePocDeletedToUndeployed_AKeyANewerPocTook_GetsAKeyOfItsOwn()
    {
        await using var db = new AgentSmithDbContext(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBefore);
        await InsertAsync(db, 1, "weather", "weather-old", null, "deleted");
        await InsertAsync(db, 2, "weather", "weather", "weather", "ready");
        await InsertAsync(db, 3, "alone", "alone", null, "deleted");

        await migrator.MigrateAsync();

        var rows = await db.Set<Poc>().AsNoTracking().OrderBy(p => p.Id).Select(p => new { p.Name, p.Branch, p.Folder }).ToListAsync();
        rows.Select(r => (r.Name, r.Branch, r.Folder)).Should().Equal(
            ("weather-old-1", "poc/main/weather-old-1", "pocs/weather-old-1"), ("weather", "poc/main/weather", "pocs/weather"),
            ("alone", "poc/main/alone", "pocs/alone"));
    }

    private static Task InsertAsync(AgentSmithDbContext db, long id, string name, string address, string? liveName, string state) =>
        db.Database.ExecuteSqlRawAsync("INSERT INTO Pocs (Id, Name, LiveName, Project, Target, Folder, Branch, Owner, OwnerName, State, "
            + $"Replicas, Title, Address, Extensions, CreatedAt, UpdatedAt) VALUES ({id}, '{name}', {(liveName is null ? "NULL" : $"'{liveName}'")}, "
            + $"'poc-ann', 'main', 'pocs/{name}', 'poc/main/{name}', 'ann-sub', 'Ann', '{state}', 1, '{name}', '{address}', 0, {Stamp}, {Stamp})");
}

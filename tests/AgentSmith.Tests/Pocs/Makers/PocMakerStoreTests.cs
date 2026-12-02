using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Pocs.Makers;

/// <summary>
/// 2026-12-01-9351b: who makes a PoC in the store — a co-maker added once with its audit entry, removed by id, a new owner
/// who leaves the co-maker list while the former owner joins it; the list of a person's PoCs is what they own or co-make;
/// a run belongs to a PoC when its last run, a revision or an audit entry names it.
/// </summary>
public sealed class PocMakerStoreTests : IDisposable
{
    private static readonly PocPerson Ann = new("ann-person", "Ann");
    private static readonly PocPerson Bob = new("bob-person", "Bob");
    private static readonly PocPerson Cid = new("cid-person", "Cid");

    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;
    private readonly CancellationToken _ct = CancellationToken.None;

    public PocMakerStoreTests() => _db = MigratedStoreTemplate.Context(_connection);

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task AddAsync_ACoMaker_OnceWithItsAuditEntry_TheOwnerOrATwiceAddedOneIsRefused()
    {
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("todo", "poc-ann"));
        var makers = Makers();

        (await makers.AddAsync(poc.Id, Bob, Ann, 10, _ct)).Should().BeTrue();
        (await makers.AddAsync(poc.Id, Bob, Ann, 11, _ct)).Should().BeFalse();
        (await makers.AddAsync(poc.Id, Ann, Ann, 12, _ct)).Should().BeFalse("the owner already makes it");
        (await makers.AddAsync(poc.Id + 99, Bob, Ann, 13, _ct)).Should().BeFalse();

        var row = await Read(poc.Id);
        row.Makers.Should().ContainSingle().Which.Should().Match<PocMaker>(m => m.Principal == "bob-person" && m.Name == "Bob" && m.AddedBy == "Ann");
        (row.HasMaker("bob-person"), row.IsCoMaker("bob-person"), row.IsCoMaker("ann-person")).Should().Be((true, true, false));
        (await Trail(poc.Id)).Should().ContainSingle().Which.Should().Be((PocActs.MakerAdded, "Ann", "Bob"));
    }

    [Fact]
    public async Task RemoveAsync_ById_WritesTheEntry_AnotherPocsMakerIdIsNotFound()
    {
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("todo", "poc-ann"));
        var other = await PocRows.AddAsync(_db, PocRows.Poc("shop", "poc-ann"));
        var makers = Makers();
        await makers.AddAsync(poc.Id, Bob, Ann, 10, _ct);
        var id = (await Read(poc.Id)).Makers.Single().Id;

        (await makers.RemoveAsync(other.Id, id, Ann, 11, _ct)).Should().BeNull();
        (await makers.RemoveAsync(poc.Id, id, Ann, 12, _ct)).Should().Be("Bob");

        (await Read(poc.Id)).Makers.Should().BeEmpty();
        (await Trail(poc.Id)).Select(e => e.Act).Should().Equal(PocActs.MakerAdded, PocActs.MakerRemoved);
    }

    [Fact]
    public async Task ChangeOwnerAsync_TheNewOwnerLeavesTheCoMakers_TheFormerOneJoins_ThePocMoves_TheSameOwnerIsRefused()
    {
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("todo", "poc-ann"));
        var makers = Makers();
        await makers.AddAsync(poc.Id, Bob, Ann, 10, _ct);

        (await makers.ChangeOwnerAsync(poc.Id, Bob, "poc-bob", Cid, 11, _ct)).Should().BeTrue();
        (await makers.ChangeOwnerAsync(poc.Id, Bob, "poc-bob", Cid, 12, _ct)).Should().BeFalse();

        var row = await Read(poc.Id);
        (row.Owner, row.OwnerName, row.Project, row.Folder, row.Branch).Should().Be(("bob-person", "Bob", "poc-bob", poc.Folder, poc.Branch));
        row.Makers.Select(m => m.Principal).Should().Equal("ann-person");
        (await Trail(poc.Id)).Last().Should().Be((PocActs.OwnerChanged, "Cid", "poc-ann → Bob; moved from poc-ann to poc-bob"));
    }

    [Fact]
    public async Task ListOfMakerAsync_OwnedAndCoMade_NothingElseOfTheOwner()
    {
        var mine = await PocRows.AddAsync(_db, PocRows.Poc("mine", "poc-bob"));
        var shared = await PocRows.AddAsync(_db, PocRows.Poc("shared", "poc-ann"));
        await PocRows.AddAsync(_db, PocRows.Poc("private", "poc-ann"));
        await Makers().AddAsync(shared.Id, Bob, Ann, 10, _ct);

        var rows = await new PocRepository(_db).ListOfMakerAsync("bob-person", _ct);

        rows.Select(p => p.Id).Should().Equal(shared.Id, mine.Id);
        rows.First().Makers.Should().ContainSingle(m => m.Principal == "bob-person");
    }

    [Fact]
    public async Task NamesRunAsync_LastRunRevisionOrAuditEntry_OfThatPocOnly()
    {
        var poc = PocRows.Poc("todo", "poc-ann");
        poc.LastRunId = "run-last";
        await PocRows.AddAsync(_db, poc);
        var other = await PocRows.AddAsync(_db, PocRows.Poc("shop", "poc-ann"));
        _db.Add(new PocRevision { PocId = poc.Id, Number = 1, UploadSession = "s", UploadId = "u", State = "validated", Actor = "a", RunId = "run-rev" });
        _db.Add(PocRows.Entry(poc.Id, PocActs.Stopped, "run-audit"));
        await _db.SaveChangesAsync();
        var pocs = new PocRepository(_db);

        foreach (var run in new[] { "run-last", "run-rev", "run-audit" })
            (await pocs.NamesRunAsync(poc.Id, run, _ct)).Should().BeTrue(run);
        (await pocs.NamesRunAsync(other.Id, "run-rev", _ct)).Should().BeFalse();
        (await pocs.NamesRunAsync(poc.Id, "run-elsewhere", _ct)).Should().BeFalse();
    }

    private PocMakerRepository Makers() =>
        new(_db, new AgentSmith.Infrastructure.Persistence.Services.Translators.SqliteUniqueViolationTranslator());

    private Task<Poc> Read(long id) => _db.Set<Poc>().AsNoTracking().Include(p => p.Makers).SingleAsync(p => p.Id == id);

    private async Task<List<(string Act, string Actor, string? Reason)>> Trail(long pocId) =>
        [.. (await new PocAuditRepository(_db).ListAsync(pocId, _ct)).Select(e => (e.Act, e.Actor, e.Reason))];
}

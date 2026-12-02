using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Pocs.Lifetime;

/// <summary>2026-11-23-c81ee, on SQLite: the live PoCs with their lifetime facts, latest 'expired' entry and whether a blocked
/// never-deployed PoC's upload is gone — no DateTimeOffset compared in a query; the two writes; and the act projection
/// recording an expiry's or an extension's audit act with its reason.</summary>
public sealed class PocLifetimeStoreTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;

    public PocLifetimeStoreTests() => _db = MigratedStoreTemplate.Context(_connection);

    private async Task<Poc> BlockedAsync(string name, bool keepUpload, string state = PocStates.Blocked)
    {
        var poc = PocRows.Poc(name, "poc-ann");
        (poc.State, poc.Revision, poc.ImageDigest) = (state, null, null);
        await PocRows.AddAsync(_db, poc);
        _db.Add(new PocRevision { PocId = poc.Id, Number = 1, UploadSession = "poc-upload:aa", UploadId = $"{name}-1", State = PocRevisionStates.Blocked, Actor = "ann" });
        if (keepUpload)
            _db.Add(new ReferenceFile { SessionId = "poc-upload:aa", SetId = $"{name}-1", Kind = "file", RelativePath = "a.zip", MediaType = "application/zip", Content = [1] });
        await _db.SaveChangesAsync();
        return poc;
    }

    [Fact]
    public async Task Live_ReadsTheLivePocsFacts_WithoutTheRefusedOnes()
    {
        var ready = await PocRows.AddAsync(_db, PocRows.Poc("ready", "poc-ann"));
        var kept = await BlockedAsync("kept", keepUpload: true);
        var refused = PocRows.Poc("dead", "poc-ann");
        refused.State = PocStates.Refused;
        await PocRows.AddAsync(_db, refused);

        var live = await new PocLifetimeRepository(_db).LiveAsync(default);

        live.Select(s => s.Name).Should().Equal("ready", "kept");
        live[0].Lifetime.CreatedAt.Should().Be(ready.CreatedAt);
        (await new PocLifetimeRepository(_db).ReadAsync(kept.Id, default))!.Revision.Should().BeNull();
    }

    [Fact]
    public async Task Extend_CountsAndStoresTheExpiry_Seen_StoresTheTime()
    {
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("ext", "poc-ann"));
        var repository = new PocLifetimeRepository(_db);

        await repository.ExtendAsync(poc.Id, 500, default);
        await repository.ExtendAsync(poc.Id, 900, default);
        await repository.RecordReminderSeenAsync(poc.Id, 42, default);

        var row = await _db.Set<Poc>().AsNoTracking().SingleAsync(p => p.Id == poc.Id);
        (row.Extensions, row.ExpiresAtTicks, row.ReminderSeenAtTicks).Should().Be((2, 900L, 42L));
    }

    [Fact]
    public async Task Projection_RecordsTheAuditActInPlaceOfTheActsOwn_WithItsReason()
    {
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("audit", "poc-ann"));
        var projection = new PocActedProjection();
        var at = DateTimeOffset.UtcNow;

        await projection.ApplyAsync(_db, new PocActedEvent("run-stop", at, poc.Id, PocActKinds.Delete, "poc-lifetime",
            "deployment deleted on expiry, reminder not seen; the PoC stays", 2, null, PocActs.Expired), null, default);
        await projection.ApplyAsync(_db, new PocActedEvent("run-ext", at, poc.Id, PocActs.Extended, "ann", "extension 1 of 2", null, null,
            PocActs.Extended), null, default);

        var entries = await new PocAuditRepository(_db).ListAsync(poc.Id, default);
        entries.Select(e => (e.Act, e.Reason)).Should().BeEquivalentTo(new[]
        {
            (PocActs.Expired, "deployment deleted on expiry, reminder not seen; the PoC stays, revision 2"), (PocActs.Extended, "extension 1 of 2"),
        });
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}

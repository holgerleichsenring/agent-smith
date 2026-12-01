using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Server.Services.Pocs.Detail;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace AgentSmith.Tests.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a, on the migrated SQLite store: a transfer's event becomes one 'transferred' entry carrying its
/// mark, a replay adds none; the detail's view lists hand-overs newest first and names the conversation only to its
/// owner.</summary>
public sealed class PocTransferAuditTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;

    public PocTransferAuditTests() => _db = MigratedStoreTemplate.Context(_connection);

    [Fact]
    public async Task Projection_WritesOneTransferredEntryWithItsMark_AReplayWritesNone()
    {
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("handed", "poc-ann"));
        var mark = Mark("shop", "s-1");
        var acted = new PocActedEvent("run-t", DateTimeOffset.UtcNow, poc.Id, PocActedPublisher.TransferAct, "admin-sub",
            "to shop (product, branch poc-transfer/handed)", 2, "abc", PocActs.Transferred, mark);

        await new PocActedProjection().ApplyAsync(_db, acted, null, default);
        await new PocActedProjection().ApplyAsync(_db, acted, null, default);

        var entry = (await new PocAuditRepository(_db).ListAsync(poc.Id, default)).Should().ContainSingle().Subject;
        (entry.Act, entry.Actor, entry.RunId).Should().Be((PocActs.Transferred, "admin-sub", "run-t"));
        PocTransferMark.FromJson(entry.TransferJson).Should().Be(mark);
    }

    [Fact]
    public async Task View_ListsNewestFirst_TheConversationOnlyForItsOwner()
    {
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("twice", "poc-ann"));
        _db.Add(new AgentSmith.Infrastructure.Persistence.Entities.PocAuditEntry
            { PocId = poc.Id, AtTicks = 1, Actor = "admin-sub", Act = PocActs.Transferred, RunId = "r1", TransferJson = Mark("shop", "s-1").ToJson() });
        _db.Add(new AgentSmith.Infrastructure.Persistence.Entities.PocAuditEntry
            { PocId = poc.Id, AtTicks = 2, Actor = "admin-sub", Act = PocActs.Transferred, RunId = "r2", TransferJson = Mark("duo", "s-2").ToJson() });
        _db.Add(PocRows.Entry(poc.Id, PocActs.Deployed, "r0"));
        await _db.SaveChangesAsync();
        var entries = await new PocAuditRepository(_db).ListAsync(poc.Id, default);

        var owner = PocTransferView.Of(entries, "admin-sub");
        var other = PocTransferView.Of(entries, "ann");

        owner.Select(v => (v.Project, v.SessionId, v.By)).Should().Equal(("duo", "s-2", "Admin"), ("shop", "s-1", "Admin"));
        other.Should().HaveCount(2).And.OnlyContain(v => v.SessionId == null && v.DialogId == null);
    }

    private static PocTransferMark Mark(string project, string session) =>
        new(project, "product", "poc-transfer/x", "poc/x", "abc", 2, session, "d-" + session, "admin-sub", "Admin");

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}

using AgentSmith.Contracts.Commands;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace AgentSmith.Tests.Pocs.Scan;

/// <summary>2026-12-02-765fe: the code scan and build steps of many runs in one query — the latest row per run and command
/// wins, other commands and other runs are left out.</summary>
public sealed class PocScanStepRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;

    public PocScanStepRepositoryTests() => _db = MigratedStoreTemplate.Context(_connection);

    [Fact]
    public async Task StatusesAsync_TheLatestRowPerRunAndScanCommand_Wins()
    {
        foreach (var id in new[] { "run-a", "run-b", "run-c" })
            _db.Add(new Run { Id = id, Project = "poc-ann", Pipeline = PipelinePresets.PocDeployName, TicketId = "", Status = "running", StartedAt = DateTimeOffset.UtcNow });
        _db.AddRange(
            Step("run-a", 1, CommandNames.PocCodeScan, "running"), Step("run-a", 1, CommandNames.PocCodeScan, "success"),
            Step("run-a", 4, CommandNames.PocPipelineBuild, "running"), Step("run-a", 2, CommandNames.PocSourceCommit, "success"),
            Step("run-b", 1, CommandNames.PocCodeScan, "failed"), Step("run-c", 1, CommandNames.PocCodeScan, "success"));
        await _db.SaveChangesAsync();

        var statuses = await new PocScanStepRepository(_db).StatusesAsync(["run-a", "run-b"], default);

        statuses.Should().BeEquivalentTo(new Dictionary<(string, string), string>
        {
            [("run-a", CommandNames.PocCodeScan)] = "success", [("run-a", CommandNames.PocPipelineBuild)] = "running",
            [("run-b", CommandNames.PocCodeScan)] = "failed",
        });
    }

    private static RunStep Step(string runId, int index, string command, string status) =>
        new() { RunId = runId, StepIndex = index, StepName = command, CommandName = command, Status = status };

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}

using FluentAssertions;

namespace AgentSmith.Tests.Architecture;

/// <summary>
/// 2026-11-29-c7c2f: the repairs write through their run — the handler and kinds live in Application and reach the
/// stores and the pump's drop through contracts — so no server file of theirs writes to a tracker or a repository and
/// the server-writes baseline does not grow.
/// </summary>
public sealed class RepairServerWritesTests
{
    private static readonly string[] RepairServerFiles =
    [
        "AgentSmith.Server/Extensions/AdminRepairEndpoints.cs",
        "AgentSmith.Server/Services/Admin/Repairs/RepairRun.cs",
        "AgentSmith.Server/Services/Admin/Repairs/ConversationTranscripts.cs",
        "AgentSmith.Server/Services/Admin/Repairs/ConfigChangePreview.cs",
        "AgentSmith.Server/Services/Admin/Repairs/AdminRepairExtensions.cs",
    ];

    [Fact]
    public void ServerWrites_BaselineUnchangedByRepairs()
    {
        var baseline = File.ReadAllLines(Path.Combine(ArchitectureSources.TestSourceRoot, "Architecture", "server-writes-baseline.txt"));

        foreach (var file in RepairServerFiles)
        {
            var path = Path.Combine(ArchitectureSources.BackendRoot, file);
            File.Exists(path).Should().BeTrue(file);
            ServerWritesScanner.Writes(File.ReadAllText(path)).Should().BeFalse($"{file} starts a run; the run writes");
            baseline.Should().NotContain(file);
        }
        baseline.Count(l => l.Length > 0 && !l.StartsWith('#')).Should().Be(13, "the baseline only shrinks");
    }
}

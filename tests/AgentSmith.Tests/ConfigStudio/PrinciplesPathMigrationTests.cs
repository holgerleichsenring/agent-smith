using System.Text.Json;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using AgentSmith.Infrastructure.Migration.Services.ConfigDocuments;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.ConfigStudio;

/// <summary>
/// 2026-11-30-de1eb: nothing reads the retired methodology directory any more, so a stored coding_principles_path
/// pointing into it — on the project or on one of its pipelines — moves to the current one once; a project naming
/// none is not re-saved.
/// </summary>
public sealed class PrinciplesPathMigrationTests
{
    [Fact]
    public void RetiredPrefix_Rewritten_OthersNotSaved()
    {
        using var harness = new DbConfigTestHarness();
        harness.Import(Yaml);

        Migration(harness).Rewrite(harness.DocStore).Should().Be(1, "only the project naming the retired path");

        var moved = Json(harness, "moved");
        moved.GetProperty("CodingPrinciplesPath").GetString().Should().Be(".codeably/contexts/default/principles.md");
        moved.GetProperty("Pipelines")[0].GetProperty("CodingPrinciplesPath").GetString().Should().Be(".codeably/principles.md");
        Version(harness, "kept").Should().Be(1, "a path outside the retired directory is the operator's own choice");
        Migration(harness).Rewrite(harness.DocStore).Should().Be(0, "a second migrate finds nothing");
    }

    private static PrinciplesPathMigration Migration(DbConfigTestHarness harness) =>
        new(harness.Assembler, NullLogger<PrinciplesPathMigration>.Instance);

    private static JsonElement Json(DbConfigTestHarness harness, string id) => JsonDocument.Parse(
        harness.DocStore.LoadAll().Single(r => r.Type == ConfigDocTypes.Project && r.Id == id).Doc).RootElement.Clone();

    private static int Version(DbConfigTestHarness harness, string id) =>
        harness.DocStore.LoadAll().Single(r => r.Type == ConfigDocTypes.Project && r.Id == id).Version;

    private const string Yaml = """
        agents:
          claude-default:
            type: claude
            model: sonnet-4
        repos:
          test-repo:
            type: github
            url: https://github.com/test/repo
            auth: token
        trackers:
          t:
            type: github
            auth: token
        projects:
          moved:
            agent: claude-default
            tracker: t
            repos: [test-repo]
            coding_principles_path: .agentsmith/contexts/default/principles.md
            pipelines:
              - name: code
                coding_principles_path: .agentsmith/principles.md
          kept:
            agent: claude-default
            tracker: t
            repos: [test-repo]
            coding_principles_path: docs/principles.md
        """;
}

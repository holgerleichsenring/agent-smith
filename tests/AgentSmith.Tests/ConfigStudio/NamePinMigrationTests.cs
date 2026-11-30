using System.Text.Json;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using AgentSmith.Infrastructure.Migration.Services.ConfigDocuments;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.ConfigStudio;

/// <summary>
/// 2026-11-30-de1ed: every tracker stored before the codeably defaults keeps its board's agent-smith words through an
/// explicit pin — the lifecycle states it leaves unnamed and, on Jira, the assignee; a tracker it does not change is
/// not re-saved.
/// </summary>
public sealed class NamePinMigrationTests
{
    private static readonly string[] States = ["pending", "enqueued", "in-progress", "done", "failed", "waiting", "shortfall"];

    [Fact]
    public void TrackerWithoutLabelNames_PinsAgentSmithWords()
    {
        using var harness = Harness();

        Migration(harness).Rewrite(harness.DocStore).Should().Be(4, "bare, partly named, jira and blank-named; the fully named one stays");

        var names = LabelNames(harness, "bare");
        names.Should().HaveCount(7);
        foreach (var state in States) names[state].Should().Be("agent-smith:" + state);
        Migration(harness).Rewrite(harness.DocStore).Should().Be(0, "a second migrate finds nothing");
    }

    [Fact]
    public void PartlyNamedTracker_PinsOnlyUnnamedStates()
    {
        using var harness = Harness();
        Migration(harness).Rewrite(harness.DocStore);

        var names = LabelNames(harness, "partly");
        names["in_progress"].Should().Be("bot:working", "the operator's own name stays, under the operator's own key");
        names.Should().NotContainKey("in-progress");
        names["approved-set"].Should().Be("bot:approved");
        names["pending"].Should().Be("agent-smith:pending");

        var blank = LabelNames(harness, "blank");
        blank["done"].Should().Be("agent-smith:done", "a blank name is no name");
    }

    [Fact]
    public void TrackerWithLabelNames_Unchanged_NotSaved()
    {
        using var harness = Harness();
        Migration(harness).Rewrite(harness.DocStore);

        Row(harness, "named").Version.Should().Be(1);
        LabelNames(harness, "named")["done"].Should().Be("bot:done");
    }

    [Fact]
    public void JiraWithoutAssignee_PinsAgentSmith()
    {
        using var harness = Harness();
        Migration(harness).Rewrite(harness.DocStore);

        Json(harness, "jira").GetProperty("AssigneeName").GetString().Should().Be("Agent Smith");
        Json(harness, "jira-named").GetProperty("AssigneeName").GetString().Should().Be("Bot User");
        var bare = Json(harness, "bare");
        (!bare.TryGetProperty("AssigneeName", out var gh) || gh.ValueKind == JsonValueKind.Null)
            .Should().BeTrue("only a Jira tracker matches an assignee");
    }

    [Fact]
    public void JiraWithALegacyProjectAssignee_KeepsWhatTheFoldHandsIt()
    {
        using var harness = new DbConfigTestHarness();
        harness.Import(LegacyYaml);

        Migration(harness).Rewrite(harness.DocStore);

        var tracker = Json(harness, "board");
        (!tracker.TryGetProperty("AssigneeName", out var assignee) || assignee.ValueKind == JsonValueKind.Null)
            .Should().BeTrue("the project's jira_trigger block still supplies 'Bot' on every load; a pin would replace it");
        LabelNames(harness, "board")["done"].Should().Be("agent-smith:done");
    }

    [Fact]
    public void ProvenOnCreatedStore_ANewInstallationIsNeverPinned()
    {
        using var harness = Harness();

        Migration(harness).ProvenOnCreatedStore.Should().BeTrue("a new store's trackers are created after the rename");
    }

    private static DbConfigTestHarness Harness()
    {
        var harness = new DbConfigTestHarness();
        harness.Import(Yaml);
        return harness;
    }

    private static NamePinMigration Migration(DbConfigTestHarness harness) =>
        new(harness.Assembler, NullLogger<NamePinMigration>.Instance);

    private static AgentSmith.Contracts.Models.ConfigStudio.ConfigDocRow Row(DbConfigTestHarness harness, string id) =>
        harness.DocStore.LoadAll().Single(r => r.Type == ConfigDocTypes.Tracker && r.Id == id);

    private static JsonElement Json(DbConfigTestHarness harness, string id) =>
        JsonDocument.Parse(Row(harness, id).Doc).RootElement.Clone();

    private static Dictionary<string, string> LabelNames(DbConfigTestHarness harness, string id) =>
        Json(harness, id).GetProperty("LabelNames").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);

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
          bare:
            type: github
            auth: token
          partly:
            type: github
            auth: token
            label_names:
              in_progress: "bot:working"
              approved-set: "bot:approved"
          blank:
            type: github
            auth: token
            label_names:
              pending: "agent-smith:pending"
              enqueued: "agent-smith:enqueued"
              in-progress: "agent-smith:in-progress"
              done: " "
              failed: "agent-smith:failed"
              waiting: "agent-smith:waiting"
              shortfall: "agent-smith:shortfall"
          named:
            type: gitlab
            auth: token
            label_names:
              pending: "bot:pending"
              enqueued: "bot:enqueued"
              in-progress: "bot:in-progress"
              done: "bot:done"
              failed: "bot:failed"
              waiting: "bot:waiting"
              shortfall: "bot:shortfall"
          jira:
            type: jira
            url: https://jira.example.test/
            auth: token
            label_names:
              pending: "bot:pending"
              enqueued: "bot:enqueued"
              in-progress: "bot:in-progress"
              done: "bot:done"
              failed: "bot:failed"
              waiting: "bot:waiting"
              shortfall: "bot:shortfall"
          jira-named:
            type: jira
            url: https://jira.example.test/
            auth: token
            assignee_name: "Bot User"
            label_names:
              pending: "bot:pending"
              enqueued: "bot:enqueued"
              in-progress: "bot:in-progress"
              done: "bot:done"
              failed: "bot:failed"
              waiting: "bot:waiting"
              shortfall: "bot:shortfall"
        projects:
          p:
            agent: claude-default
            tracker: bare
            repos: [test-repo]
        """;

    private const string LegacyYaml = """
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
          board:
            type: jira
            url: https://jira.example.test/
            auth: token
        projects:
          alpha:
            agent: claude-default
            tracker: board
            repos: [test-repo]
            jira_trigger:
              assignee_name: "Bot"
        """;
}

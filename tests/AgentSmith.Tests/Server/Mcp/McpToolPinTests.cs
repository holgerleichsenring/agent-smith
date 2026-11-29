using AgentSmith.Server.Extensions;
using AgentSmith.Server.Mcp;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2g: every tool of both catalogs and every binding is pinned in mcp-tool-pins.tsv. A changed tool text,
/// a rebound value or a swapped fixed value fails here until the file is regenerated with AGENTSMITH_WRITE_MCP_PINS=1,
/// so the change is a reviewed diff line and the file's history is the audit.
/// </summary>
public sealed class McpToolPinTests
{
    [Fact]
    public void McpToolPins_EveryToolHash_MatchesItsRow()
    {
        var rows = McpToolPins.Composed();
        if (Environment.GetEnvironmentVariable(McpToolPins.WriteFlag) == "1")
        {
            File.WriteAllText(McpToolPins.FilePath, Header + string.Join("\n", rows) + "\n");
            return;
        }

        rows.Should().Equal(McpToolPins.Pinned(),
            $"a tool's text or binding changed; regenerate {McpToolPins.FileName} with {McpToolPins.WriteFlag}=1 and read the diff");
    }

    [Fact]
    public void McpToolPins_AChangedDescription_FailsUntilRegenerated()
    {
        var changed = Changed(tool => tool.Name == "needs_me" ? tool with { Description = tool.Description + " Now." } : tool);

        var (gone, added) = Diff(changed);

        gone.Should().ContainSingle().Which.Should().StartWith($"{McpResourceMetadata.EndpointPath}\tneeds_me\t");
        added.Should().ContainSingle().Which.Should().StartWith($"{McpResourceMetadata.EndpointPath}\tneeds_me\t")
            .And.NotBe(gone.Single(), "the regenerated row carries the new hash");
    }

    [Fact]
    public void McpToolPins_ARebindingOfOneAspect_FailsOnItsBindingRow()
    {
        var changed = Changed(tool => tool.Name != "read_series" ? tool : tool with
        {
            Bindings = [.. tool.Bindings.Select(b => b.Value == "changes" ? b with { Template = "/api/series-runs/{seriesId}" } : b)],
        });

        var (gone, added) = Diff(changed);

        gone.Should().HaveCount(2).And.ContainSingle(row => row.Contains("\tchanges\t"));
        added.Should().HaveCount(2).And.ContainSingle(row => row.Contains("\tchanges\tGET\t/api/series-runs/{seriesId}\t"));
    }

    [Fact]
    public void McpToolPins_TwoActionsSwappingAFixedValue_FailOnTheirRows()
    {
        var repair = AdminCatalog.Composed().Tools.Single(t => t.Name == "repair");
        IReadOnlyList<McpArgument> Of(string value) => repair.Bindings.Single(b => b.Value == value).Arguments;
        var changed = Changed(tool => tool.Name != repair.Name ? tool : tool with
        {
            Bindings = [.. tool.Bindings.Select(b => b.Value switch
            {
                "queue_drop" => b with { Arguments = Of("queue_requeue") },
                "queue_requeue" => b with { Arguments = Of("queue_drop") },
                _ => b,
            })],
        });

        var (gone, added) = Diff(changed);

        gone.Should().HaveCount(3, "the repair hash row and both swapped binding rows");
        added.Should().HaveCount(3).And.Contain(row => row.Contains("\tqueue_drop\tPOST\t/api/admin/repairs/queue-requeue\t"));
    }

    private const string Header =
        "# 2026-11-29-c7c2g: the MCP tools of both servers. A row per tool (endpoint, tool, sha256), then a row per\n"
        + "# binding (endpoint, tool, value, method, route, arguments). Regenerate with AGENTSMITH_WRITE_MCP_PINS=1.\n";

    private static IReadOnlyList<string> Changed(Func<McpTool, McpTool> change) =>
    [
        .. McpToolPins.Rows(McpResourceMetadata.EndpointPath, OperatorCatalog.Composed().Tools.Select(change)),
        .. McpToolPins.Rows(McpAdminHostExtensions.EndpointPath, AdminCatalog.Composed().Tools.Select(change)),
    ];

    private static (IReadOnlyList<string> Gone, IReadOnlyList<string> Added) Diff(IReadOnlyList<string> rows)
    {
        var pinned = McpToolPins.Pinned();
        return ([.. pinned.Except(rows)], [.. rows.Except(pinned)]);
    }
}

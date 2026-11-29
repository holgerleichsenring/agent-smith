using System.Text.RegularExpressions;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Mcp;
using AgentSmith.Tests.Prompts;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-2615: the codeably-operator client skill ships from agent-smith-skills, the tools from this repository.
/// Its Tools table is its one citation of tool names, so the table is read from the pinned catalog and held against the
/// catalog of the server each row names, and every `tool(value)` in its prose is held against the table.
/// </summary>
public sealed partial class CodeablyOperatorSkillTests
{
    private const string SkillPath = "skills/_clients/codeably-operator/SKILL.md";

    [Fact]
    public void CodeablyOperatorSkill_EveryToolAndValueInItsTable_IsInTheNamedCatalog()
    {
        var skill = PackagedMaster.ReadEntry(SkillPath);

        Rows(skill).Should().NotBeEmpty("the skill's Tools table is how it names the tools");
        Drift(skill).Should().BeEmpty("the skill names only tools and values its server offers");
    }

    [Fact]
    public void CodeablyOperatorSkill_AValueTheCatalogLacks_IsReported()
    {
        const string skill = """
            | Tool | Server | Values | What it answers |
            |---|---|---|---|
            | read_series | /api/mcp | `overview`, `history` | A series. |
            | read_state | /api/mcp | `runs` | The installation. |
            | merge | /api/mcp | — | Merges. |

            Call `read_series(overview)`, then `read_run(trail)` and `merge(now)`.
            """;

        Drift(skill).Should().BeEquivalentTo(
            "/api/mcp read_series: no value 'history'",
            "/api/mcp: no tool 'read_state'",
            "prose cites read_run(trail), which is no table row",
            "prose cites merge(now), which is no table row");
    }

    private static IReadOnlyList<string> Drift(string skill)
    {
        var catalogs = new Dictionary<string, McpToolCatalog>(StringComparer.Ordinal)
        {
            [McpResourceMetadata.EndpointPath] = OperatorCatalog.Composed(),
            [McpAdminHostExtensions.EndpointPath] = AdminCatalog.Composed(),
        };
        var rows = Rows(skill);
        var problems = new List<string>();
        foreach (var (tool, server, values) in rows)
        {
            if (!catalogs.TryGetValue(server, out var catalog)) { problems.Add($"{tool}: no server '{server}'"); continue; }
            if (catalog.Find(tool) is not { } offered) { problems.Add($"{server}: no tool '{tool}'"); continue; }
            problems.AddRange(values.Except(offered.Values).Select(value => $"{server} {tool}: no value '{value}'"));
        }

        foreach (Match cite in Cite().Matches(skill))
        {
            var (tool, value) = (cite.Groups["tool"].Value, cite.Groups["value"].Value);
            var row = rows.FirstOrDefault(r => r.Tool == tool);
            var cited = row.Tool is not null && (value.Length == 0 ? row.Values.Count == 0 : row.Values.Contains(value));
            if (!cited) problems.Add($"prose cites {tool}({value}), which is no table row");
        }

        return problems;
    }

    private static IReadOnlyList<(string Tool, string Server, IReadOnlyList<string> Values)> Rows(string skill) =>
    [
        .. Row().Matches(skill).Select(row => (
            row.Groups["tool"].Value,
            row.Groups["server"].Value,
            (IReadOnlyList<string>)[.. Value().Matches(row.Groups["values"].Value).Select(v => v.Groups[1].Value)])),
    ];

    [GeneratedRegex(@"^\| (?<tool>[a-z_]+) \| (?<server>/api/[a-z/]+) \| (?<values>[^|]*) \|", RegexOptions.Multiline)]
    private static partial Regex Row();

    [GeneratedRegex("`([a-z_]+)`")]
    private static partial Regex Value();

    [GeneratedRegex(@"`(?<tool>[a-z_]+)\((?<value>[a-z_]*)\)`")]
    private static partial Regex Cite();
}

using System.Text.RegularExpressions;
using AgentSmith.Server.Mcp;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: every binding of the operator catalog names a mapped route and method, every enum value has
/// exactly one binding, every path parameter is an argument or fixed, and every description stays a description.
/// </summary>
[Trait("TestProcess", "env-3")]
[Collection(EnvVarCollection.Name)]
public sealed partial class McpCatalogTests
{
    private const int DescriptionCeiling = 300;

    private static readonly McpToolCatalog Catalog = OperatorCatalog.Composed();

    [Fact]
    public void McpCatalog_TheOperatorEndpoint_OffersTheSevenReadToolsAndTheEightActs()
    {
        Catalog.Tools.Select(t => t.Name).Should().Equal(
            "needs_me", "find", "read_project", "read_series", "read_ticket", "read_run", "read_conversation",
            "send_message", "answer", "work_it_out", "control_run", "control_series", "merge", "control_ticket", "control_project");
        Catalog.Tools.Take(7).Should().OnlyContain(t => t.Effect == McpToolEffect.Read);
        Catalog.Tools.Skip(7).Should().OnlyContain(t => t.Effect == McpToolEffect.Act, "2026-11-29-c7c2c: the acts");
        Catalog.Tools.Take(7).SelectMany(t => t.Bindings).Should().OnlyContain(b => b.Method == "GET", "a read tool calls read routes");
    }

    [Fact]
    public void McpCatalog_EveryBinding_IsAMappedRouteAndMethod()
    {
        var mapped = OperatorCatalog.Routes().Select(r => $"{r.Method} {r.Pattern}").ToHashSet(StringComparer.Ordinal);

        var unmapped = OperatorCatalog.Bindings(Catalog)
            .Select(b => $"{b.Tool.Name}/{b.Binding.Value}: {b.Binding.Method} {b.Binding.Template}")
            .Where(row => !mapped.Contains(row[(row.IndexOf(": ", StringComparison.Ordinal) + 2)..]))
            .ToList();

        unmapped.Should().BeEmpty("a binding calls a route the server maps, by its exact method and template");
    }

    [Fact]
    public void McpCatalog_EveryAspectValue_HasExactlyOneBinding()
    {
        foreach (var tool in Catalog.Tools)
        {
            if (tool.Selector is null)
            {
                tool.Bindings.Should().ContainSingle($"{tool.Name} has no selector, so one route");
                continue;
            }
            tool.Bindings.Should().OnlyContain(b => b.Value != null, $"every binding of {tool.Name} is one enum value");
            tool.Values.Should().OnlyHaveUniqueItems($"each value of {tool.Name} reaches exactly one route");
            tool.Parameters.Select(p => p.Name).Should().Contain(tool.Selector);
        }
    }

    [Fact]
    public void McpCatalog_EveryPathParameter_IsAnArgumentOrFixed()
    {
        foreach (var (tool, binding) in OperatorCatalog.Bindings(Catalog))
        {
            var keys = binding.Arguments.Where(a => a.Source == McpArgumentSource.Path).Select(a => a.Key);
            PathParameters(binding.Template).Should().BeEquivalentTo(keys, $"{tool.Name}/{binding.Value} fills every path parameter");
        }
    }

    [Fact]
    public void McpCatalog_EveryArgument_IsAParameterOfItsTool()
    {
        foreach (var (tool, binding) in OperatorCatalog.Bindings(Catalog))
            binding.Arguments.Where(a => !a.IsFixed).Select(a => a.Name)
                .Should().BeSubsetOf(tool.Parameters.Select(p => p.Name), $"{tool.Name}/{binding.Value} offers what it takes");
    }

    [Fact]
    public void McpToolDescriptions_AreAtMost300Characters()
    {
        Catalog.Tools.Where(t => t.Description.Length > DescriptionCeiling)
            .Select(t => $"{t.Name}: {t.Description.Length}")
            .Should().BeEmpty("a description says what the tool answers and which tool yields its ids; workflow is the skill's");
    }

    private static IEnumerable<string> PathParameters(string template) =>
        Parameter().Matches(template).Select(m => m.Groups["name"].Value);

    [GeneratedRegex(@"\{(?<name>[^}:?]+)(:[^}]*)?\}")]
    private static partial Regex Parameter();
}

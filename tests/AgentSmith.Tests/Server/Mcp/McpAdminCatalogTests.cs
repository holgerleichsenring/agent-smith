using System.Text.RegularExpressions;
using AgentSmith.Server.Mcp;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2e: the admin catalog — every aspect binds a mapped route by method and template, every path
/// parameter is filled, every argument is offered, and every /api/admin read route is bound to a tool and aspect.
/// </summary>
[Trait("TestProcess", "env-3")]
[Collection(EnvVarCollection.Name)]
public sealed partial class McpAdminCatalogTests
{
    private const int DescriptionCeiling = 300;

    private static readonly McpToolCatalog Catalog = AdminCatalog.Composed();

    [Fact]
    public void McpAdminCatalog_OffersTheFiveReadTools()
    {
        Catalog.Tools.Select(t => t.Name).Should().Equal(
            "inspect_run", "read_state", "read_series_record", "read_transcript", "read_live_pull_request");
        Catalog.Tools.Should().OnlyContain(t => t.Effect == McpToolEffect.Read);
    }

    [Fact]
    public void McpAdmin_EveryAspect_BindsAMappedRoute()
    {
        var mapped = OperatorCatalog.Routes().Select(r => $"{r.Method} {r.Pattern}").ToHashSet(StringComparer.Ordinal);

        var unmapped = OperatorCatalog.Bindings(Catalog)
            .Where(b => !mapped.Contains($"{b.Binding.Method} {b.Binding.Template}"))
            .Select(b => $"{b.Tool.Name}/{b.Binding.Value}: {b.Binding.Method} {b.Binding.Template}")
            .ToList();

        unmapped.Should().BeEmpty("a binding calls a route the server maps, by its exact method and template");
        foreach (var tool in Catalog.Tools.Where(t => t.Selector is not null))
            tool.Values.Should().OnlyHaveUniqueItems($"each value of {tool.Name} reaches exactly one route");
        Catalog.Tools.Where(t => t.Selector is null).Should().OnlyContain(t => t.Bindings.Count == 1);
    }

    [Fact]
    public void McpAdminCatalog_EveryPathParameterAndArgument_IsFilledAndOffered()
    {
        foreach (var (tool, binding) in OperatorCatalog.Bindings(Catalog))
        {
            var keys = binding.Arguments.Where(a => a.Source == McpArgumentSource.Path).Select(a => a.Key);
            Parameter().Matches(binding.Template).Select(m => m.Groups["name"].Value)
                .Should().BeEquivalentTo(keys, $"{tool.Name}/{binding.Value} fills every path parameter");
            binding.Arguments.Where(a => !a.IsFixed).Select(a => a.Name)
                .Should().BeSubsetOf(tool.Parameters.Select(p => p.Name), $"{tool.Name}/{binding.Value} offers what it takes");
        }
    }

    [Fact]
    public void McpAdminToolDescriptions_AreAtMost300Characters()
    {
        Catalog.Tools.Where(t => t.Description.Length > DescriptionCeiling)
            .Select(t => $"{t.Name}: {t.Description.Length}")
            .Should().BeEmpty("a description says what the tool answers and which tool yields its ids");
    }

    [Fact]
    public void McpAdminCoverage_EveryAdminReadRoute_IsBound()
    {
        var bound = OperatorCatalog.Bindings(Catalog)
            .Select(b => $"{b.Binding.Method} {b.Binding.Template}").ToHashSet(StringComparer.Ordinal);

        var unbound = OperatorCatalog.Routes()
            .Where(r => r.Method == "GET" && r.Pattern.StartsWith("/api/admin/", StringComparison.Ordinal))
            .Select(r => $"{r.Method} {r.Pattern}")
            .Where(route => !bound.Contains(route))
            .ToList();

        unbound.Should().BeEmpty("every admin read route is bound to an admin tool and aspect");
    }

    [GeneratedRegex(@"\{(?<name>[^}:?]+)(:[^}]*)?\}")]
    private static partial Regex Parameter();
}

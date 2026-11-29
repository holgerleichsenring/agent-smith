using System.Text.RegularExpressions;
using FluentAssertions;

namespace AgentSmith.Tests.Architecture;

/// <summary>
/// 2026-11-29-c7c2b: an MCP tool reads through its route and nothing else — permissions, the project-scope 404 and
/// model binding live in the route's pipeline, and a tool that reached a store or a provider directly would need a
/// second copy of every one of them. So no file under Server/Mcp names a store, repository, DbContext, provider or
/// the persistence and infrastructure assemblies.
/// </summary>
public sealed class McpRouteOnlyRuleTests
{
    private static readonly Regex Forbidden = new(
        @"\b\w*(DbContext|Repository|Store|UnitOfWork|Provider)\b|\bAgentSmith\.Infrastructure\b|\bAgentSmith\.Contracts\.Persistence\b",
        RegexOptions.Compiled);

    private static string McpRoot => Path.Combine(ArchitectureSources.BackendRoot, "AgentSmith.Server", "Mcp");

    [Fact]
    public void McpCode_ReferencesNoPersistenceStoreOrProviderType()
    {
        var offenders = Directory.EnumerateFiles(McpRoot, "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => File.ReadLines(file).Select((line, i) => (file, line, number: i + 1)))
            .Where(l => !l.line.TrimStart().StartsWith("//", StringComparison.Ordinal) && Forbidden.IsMatch(l.line))
            .Select(l => $"{Path.GetRelativePath(ArchitectureSources.BackendRoot, l.file)}:{l.number}: {l.line.Trim()}")
            .ToList();

        Directory.Exists(McpRoot).Should().BeTrue();
        offenders.Should().BeEmpty("a tool calls its route; the route owns every read of a store or provider");
    }

    [Theory]
    [InlineData("    AgentSmithDbContext db,")]
    [InlineData("public sealed class X(RunRepository runs)")]
    [InlineData("    IRunArtifactStore artifacts,")]
    [InlineData("using AgentSmith.Infrastructure.Persistence;")]
    [InlineData("    ITicketProvider tickets)")]
    public void Rule_HasTeeth_EachShapeMatches(string line) => Forbidden.IsMatch(line).Should().BeTrue();

    [Fact]
    public void Rule_LeavesTheRouteCallAlone() =>
        Forbidden.IsMatch("internal sealed class McpRouteInvoker(IHttpClientFactory clients)").Should().BeFalse();
}

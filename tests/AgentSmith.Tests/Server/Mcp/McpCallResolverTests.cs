using System.Text.Json;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Tools;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-11-29-c7c2b: a call reaches one binding, and nothing it passes is silently dropped.</summary>
public sealed class McpCallResolverTests
{
    private readonly McpCallResolver _resolver = new();

    [Fact]
    public void McpToolsCall_AnArgumentTheBindingDoesNotTake_IsRefusedNamingTheOnesItTakes()
    {
        var resolution = _resolver.Resolve(new FindTool().Tool, Args(new { kind = "pull_request", project = "alpha" }));

        resolution.Call.Should().BeNull();
        resolution.Refusal.Should().Be("find kind=pull_request takes no project; it takes offset, page_size.");
    }

    [Fact]
    public void Resolve_TheSelectorValue_PicksItsBinding()
    {
        var resolution = _resolver.Resolve(new FindTool().Tool, Args(new { kind = "ticket", project = "alpha", limit = 5 }));

        resolution.Call!.Binding.Template.Should().Be("/api/tickets");
        resolution.Call.Arguments.Keys.Should().BeEquivalentTo("project", "limit");
    }

    [Fact]
    public void Resolve_AnUnknownSelectorValue_NamesTheValues()
    {
        var resolution = _resolver.Resolve(new ReadSeriesTool().Tool, Args(new { aspect = "tickets", series_id = "s" }));

        resolution.Refusal.Should().Be("read_series takes aspect as one of: overview, changes, measurement.");
    }

    [Fact]
    public void Resolve_AMissingPathArgument_IsRefusedNamingIt()
    {
        var resolution = _resolver.Resolve(new ReadRunTool().Tool, Args(new { aspect = "spec", run_id = "r" }));

        resolution.Refusal.Should().Be("read_run aspect=spec needs spec_id as a non-empty value.");
    }

    [Theory]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData(" ")]
    public void Resolve_ADotOrBlankPathValue_IsRefused(string value)
    {
        _resolver.Resolve(new ReadRunTool().Tool, Args(new { aspect = "overview", run_id = value })).Call.Should().BeNull(
            "a dot segment would reach another route than the one bound");
    }

    [Fact]
    public void Resolve_ANullArgument_CountsAsNotPassed()
    {
        var resolution = _resolver.Resolve(new FindTool().Tool, Args(new { kind = "project", project = (string?)null }));

        resolution.Call.Should().NotBeNull();
    }

    [Fact]
    public void Resolve_AToolWithoutASelector_TakesItsOneBinding()
    {
        var resolution = _resolver.Resolve(new NeedsMeTool().Tool, Args(new { include_admin_holds = true }));

        resolution.Call!.Binding.Template.Should().Be("/api/tickets");
    }

    internal static IReadOnlyDictionary<string, JsonElement> Args(object arguments) =>
        JsonSerializer.SerializeToElement(arguments).EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
}

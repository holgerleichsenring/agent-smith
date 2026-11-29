using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Tools;
using FluentAssertions;
using ModelContextProtocol.Protocol;
using static AgentSmith.Tests.Server.Mcp.McpCallResolverTests;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-11-29-c7c2b: a route's answer, compacted and paged where it is one array, an error where it is not 2xx.</summary>
public sealed class McpResultRendererTests
{
    private readonly McpResultRenderer _renderer = new(new McpJsonCompactor(), new McpArrayPager());

    [Fact]
    public void Render_Json_DropsNullAndEmptyMembersAndIsMinified()
    {
        var text = Render(Run(), Json("""{ "a": 1, "b": null, "c": "", "d": [], "e": { "f": null }, "g": false, "h": [null, 0] }"""));

        text.Should().Be("""{"a":1,"g":false,"h":[null,0]}""");
    }

    [Fact]
    public void Render_NonAscii_IsWrittenAsItIs()
    {
        Render(Run(), Json("""{ "title": "Grüße <b>" }""")).Should().Be("""{"title":"Grüße <b>"}""");
    }

    [Fact]
    public void Render_AnOffsetPagedArray_IsOnePageWithTheTotalAndTheNextOffset()
    {
        var call = Call(new FindTool().Tool, new { kind = "project", offset = 1, page_size = 2 });

        Render(call, Json("""["a","b","c","d"]""")).Should().Be("""{"items":["b","c"],"total":4,"next_offset":3}""");
    }

    [Fact]
    public void Render_TheLastPage_CarriesNoNextOffset()
    {
        var call = Call(new FindTool().Tool, new { kind = "project", offset = 2 });

        Render(call, Json("""["a","b","c"]""")).Should().Be("""{"items":["c"],"total":3}""");
    }

    [Fact]
    public void Render_APagedBindingWithoutPagingArguments_DefaultsToTwentyFive()
    {
        var rows = "[" + string.Join(",", Enumerable.Range(0, 30)) + "]";

        Render(Call(new FindTool().Tool, new { kind = "project" }), Json(rows)).Should().EndWith("\"total\":30,\"next_offset\":25}");
    }

    [Fact]
    public void Render_APagingArgumentThatIsNoInteger_ReadsAsItsDefault()
    {
        var call = Call(new FindTool().Tool, new { kind = "project", offset = "1", page_size = 1.5 });

        Render(call, Json("""["a","b"]""")).Should().Be("""{"items":["a","b"],"total":2}""");
    }

    [Fact]
    public void Render_AHugePageSize_DoesNotOverflowIntoANextOffset()
    {
        var call = Call(new FindTool().Tool, new { kind = "project", offset = 1, page_size = int.MaxValue });

        Render(call, Json("""["a","b"]""")).Should().Be("""{"items":["b"],"total":2}""");
    }

    [Fact]
    public void Render_ARouteThatPagesItself_IsNotPagedAgain()
    {
        Render(Call(new FindTool().Tool, new { kind = "ticket" }), Json("""[1,2]""")).Should().Be("[1,2]");
    }

    [Fact]
    public void Render_Markdown_TravelsAsItCame()
    {
        Render(Run(), new McpRouteAnswer(200, "text/markdown", "# Result\n\n  done")).Should().Be("# Result\n\n  done");
    }

    [Fact]
    public void Render_ANon2xxAnswer_IsAnErrorCarryingTheRoutesText()
    {
        var forbidden = _renderer.Render(new McpRouteAnswer(403, "application/json", """{"missing":["dialog.write"]}"""), Run());
        var hidden = _renderer.Render(new McpRouteAnswer(404, null, ""), Run());

        forbidden.IsError.Should().BeTrue();
        TextOf(forbidden).Should().Be("""The route answered 403: {"missing":["dialog.write"]}""");
        TextOf(hidden).Should().Be("The route answered 404.");
    }

    [Fact]
    public void Refusal_IsAnErrorResult()
    {
        var refusal = _renderer.Refusal("no");

        refusal.IsError.Should().BeTrue();
        TextOf(refusal).Should().Be("no");
    }

    private string Render(McpCall call, McpRouteAnswer answer) => TextOf(_renderer.Render(answer, call));

    private static McpRouteAnswer Json(string body) => new(200, "application/json", body);

    private static McpCall Run() => Call(new ReadRunTool().Tool, new { aspect = "overview", run_id = "r" });

    private static McpCall Call(McpTool tool, object arguments) => new McpCallResolver().Resolve(tool, Args(arguments)).Call!;

    private static string TextOf(CallToolResult result) => ((TextContentBlock)result.Content.Single()).Text;
}

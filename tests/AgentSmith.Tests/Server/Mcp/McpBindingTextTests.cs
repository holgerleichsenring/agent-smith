using AgentSmith.Server.Mcp;
using FluentAssertions;
using Microsoft.AspNetCore.Http;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-11-29-c7c2g: a binding as the hash covers it and the pin file shows it.</summary>
public sealed class McpBindingTextTests
{
    private static readonly McpBindingText Text = new();

    private static readonly McpBinding Binding = new("drop", HttpMethods.Post, "/api/admin/repairs/{kind:alpha}/{id}",
    [
        McpArgument.Fixed(McpArgumentSource.Path, "kind", "queue-drop"),
        McpArgument.Path("run_id", "id"),
        McpArgument.Fixed(McpArgumentSource.Body, "mode", "hard"),
        McpArgument.Flag("all", "scope", "all"),
        McpArgument.Body("reason"),
    ], McpPaging.Offset);

    [Fact]
    public void Route_FillsTheFixedPathValues()
    {
        Text.Route(Binding).Should().Be("/api/admin/repairs/queue-drop/{id}");
    }

    [Theory]
    [InlineData("/api/x/{kind?}")]
    [InlineData("/api/x/{*kind}")]
    [InlineData("/api/x/{kind=all}")]
    public void Route_FillsAFixedValueOfAnyParameterForm(string template)
    {
        var binding = McpBinding.Get(null, template, McpArgument.Fixed(McpArgumentSource.Path, "kind", "a$1b"));

        Text.Route(binding).Should().Be("/api/x/a$1b", "the value is filled in literally");
    }

    [Fact]
    public void Arguments_NameEveryBindingExceptTheFilledPath()
    {
        Text.Arguments(Binding).Should()
            .Be("run_id>path:id body:mode=hard all?query:scope=all reason>body:reason paged:offset");
    }

    [Fact]
    public void Arguments_OfABindingThatTakesNone_IsADash()
    {
        Text.Arguments(McpBinding.Get(null, "/api/admin/health")).Should().Be("-");
    }

    [Fact]
    public void Hash_ChangesWithABindingAndNotWithoutOne()
    {
        var hash = new McpToolHash(new McpToolSchema(), Text);
        var tool = new McpTool("t", "d", "action", [new("action", McpParameterType.String, "")], [Binding], McpToolEffect.Act);

        hash.Of(tool).Should().Be(hash.Of(tool with { }), "the hash is a function of the record").And.HaveLength(64);
        hash.Of(tool with { Bindings = [Binding with { Method = HttpMethods.Delete }] }).Should().NotBe(hash.Of(tool));
    }
}

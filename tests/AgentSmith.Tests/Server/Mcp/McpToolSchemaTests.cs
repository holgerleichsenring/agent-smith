using System.Text.Json;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Tools;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-11-29-c7c2b: a tool as tools/list offers it.</summary>
public sealed class McpToolSchemaTests
{
    private readonly McpToolSchema _schema = new();

    [Fact]
    public void Describe_TheSelector_IsARequiredEnumOfTheBoundValues()
    {
        var tool = _schema.Describe(new ReadSeriesTool().Tool);
        var aspect = tool.InputSchema.GetProperty("properties").GetProperty("aspect");

        aspect.GetProperty("enum").EnumerateArray().Select(v => v.GetString())
            .Should().Equal("overview", "changes", "measurement");
        tool.InputSchema.GetProperty("required").EnumerateArray().Single().GetString().Should().Be("aspect");
    }

    [Fact]
    public void Describe_AnOffsetPagedTool_OffersOffsetAndPageSizeWithItsDefault()
    {
        var properties = _schema.Describe(new FindTool().Tool).InputSchema.GetProperty("properties");

        properties.GetProperty("page_size").GetProperty("default").GetInt32().Should().Be(McpOffsetPaging.DefaultPageSize);
        properties.TryGetProperty("offset", out _).Should().BeTrue();
        _schema.Describe(new ReadSeriesTool().Tool).InputSchema.GetProperty("properties")
            .TryGetProperty("offset", out _).Should().BeFalse("no binding of read_series pages by offset");
    }

    [Fact]
    public void Describe_AReadTool_IsAnnotatedReadOnlyAndIdempotent()
    {
        var annotations = _schema.Describe(new ReadRunTool().Tool).Annotations!;

        annotations.ReadOnlyHint.Should().BeTrue();
        annotations.IdempotentHint.Should().BeTrue();
        annotations.DestructiveHint.Should().BeFalse();
    }

    [Fact]
    public void Describe_AnActTool_IsAnnotatedDestructive()
    {
        var act = new McpTool("act", "d", null, [], [McpBinding.Get(null, "/api/x")], McpToolEffect.Act);

        var annotations = _schema.Describe(act).Annotations!;

        annotations.ReadOnlyHint.Should().BeFalse();
        annotations.DestructiveHint.Should().BeTrue();
    }

    [Fact]
    public void Describe_AToolWithoutASelector_RequiresNothing()
    {
        _schema.Describe(new NeedsMeTool().Tool).InputSchema.TryGetProperty("required", out _).Should().BeFalse();
        JsonSerializer.Serialize(_schema.Describe(new NeedsMeTool().Tool).InputSchema).Should().Contain("\"type\":\"boolean\"");
    }
}

using AgentSmith.Application.Services.Pocs.GitOps;
using FluentAssertions;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-6f93: the flow mapping the variables placeholders become.</summary>
public sealed class PocFlowMapTests
{
    [Fact]
    public void Fill_ReplacesTheEntries_InNameOrder_DoubleQuoted()
    {
        var map = PocFlowMap.Fill(PocFlowMap.Empty(), [KeyValuePair.Create("old", "x")]);
        PocFlowMap.Fill(map, [KeyValuePair.Create("b", "null"), KeyValuePair.Create("a", "1")]);

        PocYamlWriter.Write([new YamlMappingNode { { "m", map } }]).Should().Be("m: {\"a\": \"1\", \"b\": \"null\"}\n");
        PocYamlWriter.Write([new YamlMappingNode { { "m", PocFlowMap.Empty() } }]).Should().Be("m: {}\n");
    }
}

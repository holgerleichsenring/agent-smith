using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Pocs;
using FluentAssertions;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-6f93: {variables} and {sealed_variables} stand only as whole values and become flow mappings of
/// double-quoted keys and values.</summary>
public sealed class PocVariablePlacerTests
{
    private static readonly PocPlainVariable[] Plain =
    [
        new("PORT", "8080", "ann", DateTimeOffset.UnixEpoch), new("DEBUG", "true", "ann", DateTimeOffset.UnixEpoch),
        new("GREETING", "say \"hi\"\nthen: go", "ann", DateTimeOffset.UnixEpoch),
    ];

    private static (PocPlacements? Placements, string? Refusal, string Text) Place(string template, IReadOnlyList<PocPlainVariable>? plain = null)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(template
            .Replace(PocPlaceholders.SealedVariables, PocPlaceholders.SealedSentinel, StringComparison.Ordinal)
            .Replace(PocPlaceholders.Variables, PocPlaceholders.VariablesSentinel, StringComparison.Ordinal)));
        var documents = stream.Documents.Select(d => (YamlMappingNode)d.RootNode).ToList();
        var (placements, refused) = new PocVariablePlacer().Place([new PocManifestFile("app.yaml", documents)], plain ?? Plain);
        return (placements, refused, PocYamlWriter.Write(documents));
    }

    [Fact]
    public void Place_AWholeValue_BecomesAQuotedFlowMapInNameOrder()
    {
        var (placements, refused, text) = Place("kind: Application\nmetadata:\n  name: poc-shop\nconfigMap: {variables}\n");

        refused.Should().BeNull();
        placements!.Variables.Should().BeTrue();
        text.Should().Contain("configMap: {\"DEBUG\": \"true\", \"GREETING\": \"say \\\"hi\\\"\\nthen: go\", \"PORT\": \"8080\"}");
        new YamlStream().Invoking(s => s.Load(new StringReader(text))).Should().NotThrow();
    }

    [Fact]
    public void Place_NoVariables_IsAnEmptyMap()
    {
        var (placements, _, text) = Place("kind: X\nconfigMap: \"{variables}\"\n", []);

        placements!.Variables.Should().BeTrue("a quoted placeholder that is the whole value is placed too");
        text.Should().Contain("configMap: {}");
    }

    [Fact]
    public void Place_TheSealedPlaceholderInASequence_IsAnEmptyMapWithItsPath()
    {
        var (placements, _, text) = Place("kind: Application\nmetadata:\n  name: poc-shop\nlist:\n  - name: web\n    sealedSecret: {sealed_variables}\n  - {sealed_variables}\n");

        placements!.Variables.Should().BeFalse();
        placements.Sealed.Should().HaveCount(2);
        placements.Sealed[0].Should().Match<PocSealedPlacement>(p => p.Kind == "Application" && p.Name == "poc-shop");
        placements.Sealed[0].Path.Should().Equal(new PocYamlStep("list", -1), new PocYamlStep(null, 0), new PocYamlStep("sealedSecret", -1));
        placements.Sealed[1].Path.Should().Equal(new PocYamlStep("list", -1), new PocYamlStep(null, 1));
        text.Should().Contain("sealedSecret: {}");
    }

    [Theory]
    [InlineData("env: \"prefix-{variables}\"\n", "{variables}")]
    [InlineData("env: |\n  a: {sealed_variables}\n", "{sealed_variables}")]
    [InlineData("{variables}: x\n", "{variables}")]
    public void Place_InsideAValueOrAsAKey_IsRefusedNamingFileAndPlaceholder(string template, string placeholder)
    {
        var (placements, refused, _) = Place("kind: X\n" + template);

        placements.Should().BeNull();
        refused.Should().Contain("app.yaml").And.Contain(placeholder).And.Contain("whole value");
    }

    [Fact]
    public void Place_InAComment_PlacesNothing()
    {
        var (placements, refused, _) = Place("kind: X  # configMap: {variables}\n");

        refused.Should().BeNull();
        (placements!.Variables, placements.HasSealed).Should().Be((false, false));
    }
}

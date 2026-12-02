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

    private static (PocPlacements? Placements, string? Refusal, string Text) Place(
        string template, IReadOnlyList<PocPlainVariable>? plain = null, bool hasSecrets = true)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(template
            .Replace(PocPlaceholders.SealedVariables, PocPlaceholders.SealedSentinel, StringComparison.Ordinal)
            .Replace(PocPlaceholders.Variables, PocPlaceholders.VariablesSentinel, StringComparison.Ordinal)));
        var documents = stream.Documents.Select(d => (YamlMappingNode)d.RootNode).ToList();
        var (placements, refused) = new PocVariablePlacer().Place([new PocManifestFile("app.yaml", documents)], plain ?? Plain, hasSecrets);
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

    // 2026-12-02-a44d: a sequence item has no key to leave out, so it stays an empty map.
    [Fact]
    public void Place_NoVariablesInASequenceItem_IsAnEmptyMap()
    {
        var (placements, _, text) = Place("kind: X\nmaps:\n  - \"{variables}\"\n", []);

        placements!.Variables.Should().BeTrue("a quoted placeholder that is the whole value is placed too");
        text.Should().Contain("- {}");
    }

    private const string Deployments = "kind: Application\nmetadata:\n  name: poc-shop\nspec:\n  deployments:\n    - name: web\n"
        + "      configMap: {variables}  # plain\n      sealedSecret: \"{sealed_variables}\"\n      replicas: 1\n";

    // 2026-12-02-a44d: a chart schema with minProperties: 1 refuses an empty map, so the key is left out instead.
    [Fact]
    public void Place_NoVariables_LeavesBothKeysOut_AndKeepsTheirSiblings()
    {
        var (placements, refused, text) = Place(Deployments, [], hasSecrets: false);

        refused.Should().BeNull();
        (placements!.Variables, placements.HasSealed).Should().Be((true, false), "a left-out {variables} still takes the place of poc-config");
        text.Should().NotContain("configMap").And.NotContain("sealedSecret").And.NotContain("{}")
            .And.Contain("  deployments:\n  - name: web\n    replicas: 1\n");
    }

    [Fact]
    public void Place_WithVariables_RendersBothKeys()
    {
        var (placements, _, text) = Place(Deployments, Plain[..1], hasSecrets: true);

        placements!.HasSealed.Should().BeTrue();
        text.Should().Contain("  - name: web\n    configMap: {\"PORT\": \"8080\"}\n    sealedSecret: {}\n    replicas: 1\n");
    }

    [Fact]
    public void Place_OnlySecretsMissing_LeavesOnlyTheSealedKeyOut()
    {
        var (placements, _, text) = Place(Deployments, Plain[..1], hasSecrets: false);

        placements!.HasSealed.Should().BeFalse();
        text.Should().Contain("configMap: {\"PORT\"").And.NotContain("sealedSecret");
    }

    [Fact]
    public void Place_NoVariablesInAFlowMapping_IsAnEmptyMap()
    {
        var (_, refused, text) = Place("kind: X\nvalues: {configMap: {variables}, sealedSecret: {sealed_variables}}\n", [], hasSecrets: false);

        refused.Should().BeNull();
        text.Should().Contain("configMap: {}").And.Contain("sealedSecret: {}");
    }

    [Fact]
    public void Place_ACrLfTemplateWithoutVariables_LeavesTheKeyOut()
    {
        var (_, refused, text) = Place(Deployments.Replace("\n", "\r\n", StringComparison.Ordinal), [], hasSecrets: false);

        refused.Should().BeNull();
        text.Should().NotContain("configMap").And.NotContain("\r").And.Contain("  - name: web\n    replicas: 1\n");
    }

    [Fact]
    public void Place_NoVariablesInsideABlockScalar_IsStillRefused()
    {
        var (placements, refused, _) = Place("kind: X\nvalues: |\n  configMap: {variables}\n", [], hasSecrets: false);

        placements.Should().BeNull();
        refused.Should().Contain("whole value");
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

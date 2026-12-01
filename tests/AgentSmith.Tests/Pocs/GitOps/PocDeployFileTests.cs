using AgentSmith.Application.Services.Pocs.GitOps;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-f674: a PoC's one file — header, template documents, poc-config, sealed documents — and what
/// codeably reads back from it.</summary>
public sealed class PocDeployFileTests
{
    private readonly PocDeployFile _file = new();

    private string Composed()
    {
        var rendered = PocRenderRig.Render().Render(PocRenderRig.StarterTemplate(), PocRenderRig.Input()).Rendered!;
        return _file.Compose("shop", rendered.Documents, _file.Documents(PocRenderRig.SealedText));
    }

    [Fact]
    public void Compose_PutsTheHeaderFirst_ThenTheTemplate_ThePocConfig_AndTheSealedDocuments()
    {
        var text = Composed();

        text.Should().StartWith(_file.Header("shop") + "\napiVersion: v1\nkind: Namespace\n");
        text.IndexOf("kind: HTTPRoute", StringComparison.Ordinal).Should().BeLessThan(text.IndexOf("kind: ConfigMap", StringComparison.Ordinal));
        text.IndexOf("kind: ConfigMap", StringComparison.Ordinal).Should().BeLessThan(text.IndexOf("kind: SealedSecret", StringComparison.Ordinal));
        text.Should().NotContain("# agent-smith: sealed for", "a provider's comment line is dropped");
    }

    [Fact]
    public void Compose_SameInput_SameBytes() => Composed().Should().Be(Composed());

    [Fact]
    public void SealedTail_IsTheDocumentsAfterPocConfig_AndRecomposesByteEqual()
    {
        var text = Composed();
        var rendered = PocRenderRig.Render().Render(PocRenderRig.StarterTemplate(), PocRenderRig.Input()).Rendered!;

        var tail = _file.SealedTail(text);

        tail.Should().ContainSingle();
        _file.Compose("shop", rendered.Documents, tail).Should().Be(text);
    }

    [Fact]
    public void SealedTail_WithoutPocConfig_IsEmpty() => _file.SealedTail("kind: Namespace\n").Should().BeEmpty();

    // 2026-12-01-6f93: a placed {variables} leaves poc-config out; the trailing SealedSecrets poc-secrets are the tail.
    [Fact]
    public void SealedTail_WithoutPocConfig_IsTheTrailingPocSecrets()
    {
        var text = _file.Compose("shop", _file.Documents("kind: Namespace\nmetadata:\n  name: poc-secrets\n"), _file.Documents(PocRenderRig.SealedText));

        _file.SealedTail(text).Should().ContainSingle().Which.Should().Match<YamlDotNet.RepresentationModel.YamlMappingNode>(d => _file.IsSealedSecrets(d));
        _file.IsSealedSecrets(_file.Documents("kind: Namespace\nmetadata:\n  name: poc-secrets\n")[0]).Should().BeFalse();
    }

    [Theory]
    [InlineData(true, "shop", true)]
    [InlineData(true, "other", false)]
    [InlineData(false, "shop", false)]
    public void IsOurs_IsTheHeaderOfThatPoc(bool header, string poc, bool ours) =>
        _file.IsOurs((header ? _file.Header("shop") + "\n" : "# someone's file\n") + "kind: ConfigMap\n", poc).Should().Be(ours);

    [Fact]
    public void IsConfig_IsTheGeneratedConfigMapOnly()
    {
        var documents = _file.Documents("kind: ConfigMap\nmetadata:\n  name: poc-config\n---\nkind: Namespace\nmetadata:\n  name: poc-config\n");

        documents.Select(_file.IsConfig).Should().Equal(true, false);
    }
}

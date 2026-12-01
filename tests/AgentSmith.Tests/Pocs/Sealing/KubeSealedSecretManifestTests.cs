using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Services.Pocs.Sealing;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Sealing;

/// <summary>2026-12-01-6f93: the SealedSecret carries no scope annotation under strict and the scope's annotation, the
/// string "true", on metadata and spec.template.metadata otherwise — also once the PoC's file rewrote it.</summary>
public sealed class KubeSealedSecretManifestTests
{
    private static string Render(string scope) =>
        new KubeSealedSecretManifest().Render("poc-shop", "poc-secrets", PocSecretTypes.Opaque, scope, [KeyValuePair.Create("API_KEY", "AgBy==")]);

    [Fact]
    public void Render_Strict_HasNoScopeAnnotation() =>
        Render(PocSecretScopes.Strict).Should().NotContain("sealedsecrets.bitnami.com").And.NotContain("annotations");

    [Theory]
    [InlineData(PocSecretScopes.NamespaceWide)]
    [InlineData(PocSecretScopes.ClusterWide)]
    public void Render_AWiderScope_AnnotatesMetadataAndTemplate_QuotedTrue_AfterTheFileRewritesIt(string scope)
    {
        var file = new PocDeployFile();
        var composed = file.Compose("shop", [], file.Documents(Render(scope)));

        composed.Split($"sealedsecrets.bitnami.com/{scope}: \"true\"").Should().HaveCount(3);
        var document = file.Documents(composed).Single();
        PocYamlTree.MapOf(document, "spec", "template", "metadata", "annotations").Should().NotBeNull();
        PocYamlTree.MapOf(document, "metadata", "annotations").Should().NotBeNull();
    }
}

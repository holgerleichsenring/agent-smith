using AgentSmith.Application.Services.Pocs.GitOps;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-6f93: Check template's variables item — each half reaches the container on its own way.</summary>
public sealed class PocVariablesReachTests
{
    private static PocTemplate Template(string text) => new([new PocTemplateFile("app.yaml", text)], []);

    private static readonly PocPlacements Both =
        new(true, [new PocSealedPlacement(PocFlowMap.Empty(), "Application", "poc-shop", [])]);

    [Fact]
    public void Check_BothPlaced_Holds_NamingThePlaceholders()
    {
        var item = new PocVariablesReach().Check(Template("kind: Application\n"), Both, deployment: false);

        item.Ok.Should().BeTrue();
        item.Sentence.Should().Contain("{variables}").And.Contain("{sealed_variables}");
    }

    [Fact]
    public void Check_OnlyPlainPlaced_WithoutAnOptionalPocSecrets_WarnsTheSecretHalf()
    {
        var item = new PocVariablesReach().Check(Template("kind: Application\n"), Both with { Sealed = [] }, deployment: false);

        item.Ok.Should().BeFalse();
        item.Sentence.Should().Contain("secret variables").And.NotContain("plain variables never");
    }

    [Fact]
    public void Check_TheReferences_OrADeployment_Hold()
    {
        var refs = Template("envFrom:\n  - configMapRef:\n      name: poc-config\n  - secretRef:\n      name: poc-secrets\n      optional: true\n");

        new PocVariablesReach().Check(refs, PocPlacements.None, deployment: false).Ok.Should().BeTrue();
        new PocVariablesReach().Check(Template("kind: X\n"), PocPlacements.None, deployment: true).Ok.Should().BeTrue();
        new PocVariablesReach().Check(Template("kind: X\n"), PocPlacements.None, deployment: false).Sentence.Should().Contain("plain variables never");
    }
}

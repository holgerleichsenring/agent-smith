using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-6f93: a placed {sealed_variables} under a strict scope is refused naming secrets.scope.</summary>
public sealed class PocSealedScopeTests
{
    private static readonly PocPlacements Sealed =
        new(false, [new PocSealedPlacement(PocFlowMap.Empty(), "Application", "poc-shop", [])]);

    [Fact]
    public void Refusal_StrictWithAPlacement_NamesTheKey_OtherwiseNone()
    {
        var target = PocRenderRig.Target();

        new PocSealedScope().Refusal(target, Sealed).Should().Contain("pocs.targets[].secrets.scope").And.Contain("namespace-wide");
        new PocSealedScope().Refusal(target, PocPlacements.None).Should().BeNull();
        target.Secrets.Scope = PocSecretScopes.NamespaceWide;
        new PocSealedScope().Refusal(target, Sealed).Should().BeNull();
        Sealed.HasSealed.Should().BeTrue();
    }
}

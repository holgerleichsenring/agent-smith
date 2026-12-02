using AgentSmith.Application.Services.Pocs.GitOps;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-6f93: with {sealed_variables} placed the sealed values go into the maps — fresh, empty when the PoC
/// has none, or missing when an unchanged seal finds no file to keep them from.</summary>
public sealed class PocSealedDocumentsTests
{
    // 2026-12-02-a44d: a seal with secrets, so {sealed_variables} is placed rather than left out.
    private static PocRendered Chart() =>
        PocRenderRig.Render().Render(PocRenderRig.Chart(), PocRenderRig.Input(seal: PocRenderRig.Seal(secrets: true))).Rendered!;

    [Fact]
    public void Placed_AFreshSeal_FillsTheMap_ANoSecretSealLeavesItEmpty_AnUnchangedOneWithoutAFileIsMissing()
    {
        var sut = PocRenderRig.SealedDocuments(new PocDeployFile());
        var fresh = Chart();
        var none = Chart();

        sut.Placed(PocRenderRig.Seal(secrets: true), null, fresh.Placements).Should().BeEmpty();
        sut.Placed(PocRenderRig.Seal(), null, none.Placements).Should().BeEmpty();
        sut.Placed(PocRenderRig.Seal(secrets: true, unchanged: true), null, Chart().Placements).Should().Equal("{sealed_variables}");
        fresh.Placements.Sealed[0].Map.Children.Should().ContainSingle();
        none.Placements.Sealed[0].Map.Children.Should().BeEmpty();
    }
}

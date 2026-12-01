using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-f674: what a PoC's file plan writes, keeps, refuses and misses, and how it moves a PoC deployed as
/// a folder.</summary>
public sealed class PocDeployFilePlanTests
{
    private readonly FakeGitOpsBranch _branch = new();
    private readonly PocDeployFile _file = new();
    private static readonly PocDeployPaths Paths = new("shop", "deploy/shop.yaml", "deploy/shop");

    private PocDeployFilePlan Plan() =>
        new(_file, new PocSealedDocuments(_file), new PocLegacyDeployFolder(_file));

    private async Task<(PocDeployChanges? Plan, string? Refusal)> RunAsync(PocSealResult seal, PocDeployPaths? paths = null) =>
        await Plan().PlanAsync(_branch.Factory().Create(null!), new BranchName("main"), paths ?? Paths, Rendered(), seal, 500, default);

    private static PocRendered Rendered() => PocRenderRig.Render().Render(PocRenderRig.StarterTemplate(), PocRenderRig.Input()).Rendered!;

    private async Task<PocDeployChanges> PlannedAsync(PocSealResult seal)
    {
        var (plan, refused) = await RunAsync(seal);
        return plan ?? throw new InvalidOperationException(refused);
    }

    private void Commit(PocDeployChanges plan)
    {
        foreach (var change in plan.Changes)
            if (change.Delete) _branch.Files.Remove(change.Path);
            else _branch.Files[change.Path] = change.Content;
    }

    [Fact]
    public async Task Plan_NoFileYet_WritesIt_WithTheSealedDocument()
    {
        var plan = await PlannedAsync(PocRenderRig.Seal(secrets: true));

        plan.Changes.Should().ContainSingle().Which.Path.Should().Be("deploy/shop.yaml");
        plan.Changes[0].Content.Should().StartWith(_file.Header("shop")).And.Contain("kind: SealedSecret");
    }

    [Fact]
    public async Task Plan_ThenAnUnchangedSeal_KeepsTheSealedDocument_AndPlansNothing()
    {
        Commit(await PlannedAsync(PocRenderRig.Seal(secrets: true)));

        var again = await PlannedAsync(PocRenderRig.Seal(secrets: true, unchanged: true));

        again.IsEmpty.Should().BeTrue();
        again.Missing.Should().BeEmpty();
    }

    [Fact]
    public async Task Plan_AnUnchangedSealWhoseDocumentTheFileLost_ReportsIt()
    {
        Commit(await PlannedAsync(PocRenderRig.Seal()));

        (await PlannedAsync(PocRenderRig.Seal(secrets: true, unchanged: true))).Missing.Should().Equal("poc-secrets.sealed.yaml");
    }

    [Fact]
    public async Task Plan_AFileCodeablyDidNotWrite_IsRefusedNamingIt()
    {
        _branch.Files["deploy/shop.yaml"] = "apiVersion: v1\nkind: ConfigMap\n";

        var (plan, refused) = await RunAsync(PocRenderRig.Seal());

        plan.Should().BeNull();
        refused.Should().Contain("deploy/shop.yaml").And.Contain("not written by codeably");
    }

    [Fact]
    public async Task Plan_APocDeployedAsAFolder_MovesToItsFile_ReusingTheFoldersSealedFile()
    {
        _branch.Files["deploy/shop/configmap.yaml"] = "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: poc-config\n";
        _branch.Files["deploy/shop/deployment.yaml"] = "kind: Deployment\n";
        _branch.Files["deploy/shop/poc-secrets.sealed.yaml"] = PocRenderRig.SealedText;

        var plan = await PlannedAsync(PocRenderRig.Seal(secrets: true, unchanged: true));

        plan.Missing.Should().BeEmpty();
        plan.Changes.Where(c => c.Delete).Select(c => c.Path).Should().Equal(
            "deploy/shop/configmap.yaml", "deploy/shop/deployment.yaml", "deploy/shop/poc-secrets.sealed.yaml");
        plan.Changes.Single(c => !c.Delete).Content.Should().Contain("AgBy3i4OJSWK+PiTySYZZA==");
    }

    [Fact]
    public async Task Plan_AFolderWithoutTheGeneratedConfigMap_IsLeftAlone()
    {
        _branch.Files["deploy/shop/notes.yaml"] = "kind: Namespace\n";
        _branch.Files["deploy/shop/sub/configmap.yaml"] = "kind: ConfigMap\nmetadata:\n  name: poc-config\n";

        (await PlannedAsync(PocRenderRig.Seal())).Changes.Should().NotContain(c => c.Delete);
    }

    [Fact]
    public async Task Plan_AnEmptyDeployRoot_NeverLooksForAFolder()
    {
        _branch.Files["shop/configmap.yaml"] = "kind: ConfigMap\nmetadata:\n  name: poc-config\n";

        var (plan, _) = await RunAsync(PocRenderRig.Seal(), new PocDeployPaths("shop", "shop.yaml", null));

        plan!.Changes.Should().ContainSingle().Which.Path.Should().Be("shop.yaml");
    }

    [Fact]
    public async Task Plan_ATruncatedOldFolderListing_IsRefusedNamingTheKey()
    {
        _branch.TruncateListings = true;
        _branch.Files["deploy/shop/a.yaml"] = "x: 1\n";

        var (plan, refused) = await RunAsync(PocRenderRig.Seal());

        plan.Should().BeNull();
        refused.Should().Contain("deploy/shop/").And.Contain("pocs.gitops.max_folder_files");
    }
}

using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: the GitOps commit — once, recorded after it landed, idempotent (2026-12-01-d644a: a conflict is
/// rebased by git, PocGitOpsGitTests),
/// published on every good end of a poc-deploy run.</summary>
public sealed class GitOpsCommitHandlerTests
{
    private readonly GitOpsCommitRig _rig = new();

    [Fact]
    public async Task Execute_CommitsTheFileOnce_AndRecordsTheDesiredStateAndFingerprintAfterIt()
    {
        var result = await _rig.RunAsync(PocRenderRig.Seal(secrets: true));

        result.IsSuccess.Should().BeTrue(result.Message);
        _rig.Branch.Writes.Should().ContainSingle().Which.Should().ContainSingle().Which.Path.Should().Be("deploy/shop.yaml");
        var file = _rig.Branch.Files["deploy/shop.yaml"];
        foreach (var kind in new[] { "Namespace", "ResourceQuota", "Deployment", "Service", "Ingress", "NetworkPolicy", "ConfigMap", "SealedSecret" })
            file.Should().Contain($"kind: {kind}\n");
        file.Should().Contain(PocRenderRig.Digest);
        (_rig.Store.Poc.Revision, _rig.Store.Poc.ImageDigest, _rig.Store.Poc.Replicas, _rig.Store.Poc.SealFingerprint)
            .Should().Be((2, PocRenderRig.Digest, 1, PocRenderRig.Seal().SealFingerprint));
        _rig.Published.Should().ContainSingle().Which.CommitSha.Should().Be("sha1");
    }

    // 2026-12-01-b518d: {host} comes from the address, the namespace, file and image from the key.
    [Fact]
    public async Task Execute_TheHostComesFromTheAddress_TheNamespaceAndFileFromTheKey()
    {
        _rig.Store.Poc = _rig.Store.Poc with { Address = "storefront" };

        var result = await _rig.RunAsync(PocRenderRig.Seal(secrets: true));

        result.IsSuccess.Should().BeTrue(result.Message);
        var file = _rig.Branch.Files["deploy/shop.yaml"];
        file.Should().Contain("storefront.").And.Contain("namespace: poc-shop").And.NotContain("shop.poc");
    }

    // 2026-12-01-ebf3a: the manifests go to the target's GitOps repo, never the project's (source) repo.
    [Fact]
    public async Task Execute_WithAGitOpsRepo_CommitsToIt_NotToTheProjectsRepo()
    {
        _rig.Pocs.Targets[0].GitopsRepo = "poc-ops";

        var result = await _rig.RunAsync(PocRenderRig.Seal());

        result.IsSuccess.Should().BeTrue(result.Message);
        _rig.Branch.Repos.Should().NotBeEmpty().And.OnlyContain(r => r == "poc-ops");
        result.Message.Should().Contain("poc-ops:deploy/shop.yaml");
    }

    [Fact]
    public async Task Execute_ARetry_CommitsNothing_AndPublishesAgain()
    {
        await _rig.RunAsync(PocRenderRig.Seal());

        var retry = await _rig.RunAsync(PocRenderRig.Seal(unchanged: true));

        retry.IsSuccess.Should().BeTrue(retry.Message);
        retry.Message.Should().Contain("already holds revision 2");
        _rig.Branch.Writes.Should().ContainSingle();
        _rig.Published.Should().HaveCount(2).And.OnlyContain(e => e.RunId == "run-1");
        _rig.Published[1].CommitSha.Should().BeNull();
        _rig.Store.Records.Should().Be(2);
    }

    // 2026-12-01-d644a: the job's clone holds the template, the PoC's file and its old folder, nothing else.
    [Fact]
    public async Task Execute_OpensASparseCloneOfTheTemplateTheFileAndTheOldFolder()
    {
        var result = await _rig.RunAsync(PocRenderRig.Seal());

        result.IsSuccess.Should().BeTrue(result.Message);
        _rig.Branch.Opened.Should().ContainSingle().Which.Should().Equal("poc-template/app/", "deploy/shop.yaml", "deploy/shop/");
    }

    // 2026-12-01-d644b: the deploy and the delete push with the target's GitOps push token; empty pushes as the repo.
    [Fact]
    public async Task Execute_DeployAndDelete_PushWithTheTargetsPushToken()
    {
        _rig.Pocs.Targets[0].GitopsRepo = "poc-ops";
        _rig.Pocs.Targets[0].GitopsPushSecret = "ops_push";

        (await _rig.RunAsync(PocRenderRig.Seal())).IsSuccess.Should().BeTrue();
        var delete = _rig.Context(null, "run-2");
        delete.Pipeline.Set(ContextKeys.PocRolloutAbsent, true);
        (await _rig.Handler().ExecuteAsync(delete, default)).IsSuccess.Should().BeTrue();

        _rig.Branch.PushedAs.Should().HaveCount(2).And.OnlyContain(r => r.Name == "poc-ops" && r.Auth == "ops_push" && r.Machine == null);
    }

    [Fact]
    public async Task Execute_WithoutAPushToken_PushesWithTheRepositorysCredential()
    {
        (await _rig.RunAsync(PocRenderRig.Seal())).IsSuccess.Should().BeTrue();

        _rig.Branch.PushedAs.Should().ContainSingle().Which.Auth.Should().BeEmpty("the catalog repo of the rig names no auth of its own");
    }

    [Fact]
    public async Task Execute_AFailedWrite_LeavesTheRowUnchanged()
    {
        _rig.Branch.FailWrites = true;

        var result = await _rig.RunAsync(PocRenderRig.Seal());

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("the host refused the push");
        _rig.Store.Records.Should().Be(0);
        _rig.Store.Poc.Revision.Should().BeNull();
        _rig.Published.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_ATruncatedDeployFolderListing_FailsNamingMaxFolderFiles()
    {
        _rig.Pocs.Gitops.MaxFolderFiles = 8;
        for (var i = 0; i < 9; i++) _rig.Branch.Files[$"deploy/shop/extra{i}.yaml"] = "x: 1\n";

        var result = await _rig.RunAsync(PocRenderRig.Seal());

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("deploy/shop/").And.Contain("more than 8 files").And.Contain("pocs.gitops.max_folder_files");
    }

    [Fact]
    public async Task Execute_AStoppedPoc_CommitsTheNewRevisionWithOneReplica()
    {
        _rig.Store.Poc = _rig.Store.Poc with { Replicas = 0, Revision = 1 };

        await _rig.RunAsync(PocRenderRig.Seal());

        _rig.Branch.Files["deploy/shop.yaml"].Should().Contain("  replicas: 1\n");
        _rig.Store.Poc.Replicas.Should().Be(1);
    }

    [Fact]
    public async Task Execute_WithoutASeal_IsRefusedNamingTheSealStep()
    {
        var result = await _rig.RunAsync(null);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("the seal step did not run");
        _rig.Branch.Writes.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_AnUnchangedSealWhoseFileTheBranchLost_ClearsTheFingerprintAndFailsNamingIt()
    {
        _rig.Store.Poc = _rig.Store.Poc with { SealFingerprint = PocRenderRig.Seal().SealFingerprint };

        var result = await _rig.RunAsync(PocRenderRig.Seal(secrets: true, unchanged: true));

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("poc-secrets.sealed.yaml");
        _rig.Store.Poc.SealFingerprint.Should().BeNull();
        _rig.Branch.Writes.Should().BeEmpty();
    }

    // 2026-12-01-6f93: a strict seal is bound to poc-secrets, which a chart placing {sealed_variables} never names.
    [Fact]
    public async Task Execute_SealedVariablesUnderAStrictScope_IsRefusedNamingTheKey_NothingCommitted()
    {
        foreach (var path in _rig.Branch.Files.Keys.Where(k => k.StartsWith("poc-template/app/", StringComparison.Ordinal)).ToList())
            _rig.Branch.Files.Remove(path);
        _rig.Branch.Files["poc-template/app/application.yaml"] = PocRenderRig.ChartTemplate;

        var result = await _rig.RunAsync(PocRenderRig.Seal(secrets: true));

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("pocs.targets[].secrets.scope of target").And.Contain("strict");
        _rig.Branch.Writes.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_SetsTheCommitSha()
    {
        var context = _rig.Context(PocRenderRig.Seal());

        await _rig.Handler().ExecuteAsync(context, default);

        context.Pipeline.Get<string>(ContextKeys.PocCommitSha).Should().Be("sha1");
    }

    // 2026-11-30-c7d6: a target whose cluster owns routing and network, and a template of one Argo Application.
    [Fact]
    public async Task Execute_AnApplicationOnlyTemplate_OnABareTarget_CommitsTheFilledApplication_AndSaysTheChecksumIsNotPlaced()
    {
        foreach (var key in _rig.Branch.Files.Keys.Where(k => k.StartsWith("poc-template/app/", StringComparison.Ordinal)).ToList())
            _rig.Branch.Files.Remove(key);
        _rig.Branch.Files["poc-template/app/application.yaml"] =
            "apiVersion: argoproj.io/v1alpha1\nkind: Application\nmetadata:\n  name: poc-{app}\n  namespace: argocd\nspec:\n"
            + "  source:\n    helm:\n      valuesObject:\n        deployments:\n          - name: web\n            image: {image}\n"
            + "            replicas: {replicas}\n        route:\n          hostname: {host}\n";
        var target = _rig.Pocs.Targets[0];
        target.Argo = null;
        var context = _rig.Context(PocRenderRig.Seal(secrets: true));

        var result = await _rig.Handler().ExecuteAsync(context, default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("Variable changes do not restart the pods: the template carries no {variables_checksum}.");
        context.Pipeline.Get<bool>(ContextKeys.PocChecksumPlaced).Should().BeFalse();
        _rig.Branch.Files.Keys.Where(k => k.StartsWith("deploy/", StringComparison.Ordinal)).Should().Equal("deploy/shop.yaml");
        _rig.Branch.Files["deploy/shop.yaml"].Should().Contain("kind: Application\n").And.Contain("name: poc-")
            .And.Contain($"@{PocRenderRig.Digest}").And.Contain("replicas: 1\n").And.Contain("kind: SealedSecret\n");
    }

    // 2026-12-01-f674: the deploy root may be the repo root.
    [Fact]
    public async Task Execute_AnEmptyDeployRoot_WritesTheFileAtTheRepoRoot()
    {
        _rig.Pocs.Targets[0].DeployRoot = "";

        var result = await _rig.RunAsync(PocRenderRig.Seal());

        result.IsSuccess.Should().BeTrue(result.Message);
        _rig.Branch.Files.Should().ContainKey("shop.yaml");
    }
}

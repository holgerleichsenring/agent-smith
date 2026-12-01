using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Tests.Pocs.Commit;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>
/// 2026-12-01-d644a, real git: a PoC target's GitOps repo is read and written through a sparse, blob-less clone and a
/// plain push — never the host's API. The template is read from the clone, the deploy file is committed and pushed, an
/// unchanged file or an absent file's removal commits nothing, a concurrent commit is rebased over, and a refused push
/// fails with git's message.
/// </summary>
public sealed class PocGitOpsGitTests
{
    private const string Template = "poc-template/app/";
    private const string File = "deploy/shop.yaml";
    private static readonly PocTargetConfig Target = new() { Name = "main" };

    private static async Task<PocGitRig?> SeededAsync()
    {
        var rig = await PocGitRig.CreateAsync();
        if (rig is null) return null;
        await rig.PushMainAsync(new Dictionary<string, string?>
        {
            ["poc-template/app/poc.yaml"] = "kind: Deployment\nimage: {image}\n",
            ["poc-template/app/README.md"] = "notes\n",
            ["deploy/other.yaml"] = "kind: Namespace\n",
        }, "template");
        return rig;
    }

    private static Task<IPocGitOpsSession> OpenAsync(PocGitRig rig) =>
        rig.GitOps().OpenAsync(rig.Repo, Target, [Template, File, "deploy/shop/"], default);

    [Fact]
    public async Task Open_ReadsTheTemplateFromASparseClone_AndCommitsTheDeployFileWithAPush()
    {
        await using var rig = await SeededAsync();
        if (rig is null) return;
        var clones = new List<string>();
        rig.Wrap = s => new FaultingSandbox(s, step => { if (step.Args?.Contains("clone") == true) clones.Add(string.Join(' ', step.Args)); return null; });

        await using var tree = await OpenAsync(rig);
        var listing = await tree.ListFilesUnderAsync("poc-template/app", 10, default);
        var template = await tree.TryReadFileAsync("poc-template/app/poc.yaml", default);
        var absent = await tree.TryReadFileAsync(File, default);
        var sha = await tree.CommitAsync([new RepoFile(File, "kind: Deployment\nimage: x\n")], "poc shop: revision 1", rig.Repo, 3, default);

        clones.Should().ContainSingle().Which.Should().Contain("--no-checkout").And.Contain("--sparse").And.Contain("--filter=blob:none");
        tree.Branch.Should().Be("main");
        listing.Files.Should().Equal("poc-template/app/README.md", "poc-template/app/poc.yaml");
        template.Should().Be("kind: Deployment\nimage: {image}\n");
        absent.Should().BeNull();
        Directory.Exists(Path.Combine(rig.Sandboxes[0], "pocs")).Should().BeFalse("only the job's paths are in the work tree");
        (await rig.OriginAsync("rev-parse", "main")).Should().Be(sha);
        (await rig.OriginAsync("show", $"main:{File}")).Should().Be("kind: Deployment\nimage: x");
        (await rig.OriginAsync("show", "--name-only", "--format=", "main")).Should().Be(File);
    }

    [Fact]
    public async Task Commit_AnUnchangedFile_CommitsNothing()
    {
        await using var rig = await SeededAsync();
        if (rig is null) return;
        await using (var first = await OpenAsync(rig))
            await first.CommitAsync([new RepoFile(File, "kind: Deployment\n")], "r1", rig.Repo, 3, default);
        var head = await rig.OriginAsync("rev-parse", "main");

        await using var again = await OpenAsync(rig);
        var held = await again.TryReadFileAsync(File, default);
        var sha = await again.CommitAsync([new RepoFile(File, "kind: Deployment\n")], "r2", rig.Repo, 3, default);

        held.Should().Be("kind: Deployment\n", "the clone reads the file exactly, trailing newline included");
        sha.Should().BeNull();
        (await rig.OriginAsync("rev-parse", "main")).Should().Be(head);
    }

    [Fact]
    public async Task Commit_TheRemovalOfAnAbsentFile_CommitsNothing()
    {
        await using var rig = await SeededAsync();
        if (rig is null) return;
        var head = await rig.OriginAsync("rev-parse", "main");

        await using var tree = await OpenAsync(rig);
        var sha = await tree.CommitAsync([RepoFile.Deletion(File)], "poc shop: delete", rig.Repo, 3, default);

        sha.Should().BeNull();
        (await rig.OriginAsync("rev-parse", "main")).Should().Be(head);
    }

    [Fact]
    public async Task Commit_ARemoval_DeletesTheFileAndTheOldFolder()
    {
        await using var rig = await SeededAsync();
        if (rig is null) return;
        await rig.PushMainAsync(new Dictionary<string, string?> { [File] = "x\n", ["deploy/shop/configmap.yaml"] = "y\n" }, "deployed");

        await using var tree = await OpenAsync(rig);
        var old = await tree.ListFilesUnderAsync("deploy/shop", 10, default);
        var sha = await tree.CommitAsync([RepoFile.Deletion(File), .. old.Files.Select(RepoFile.Deletion)], "poc shop: delete", rig.Repo, 3, default);

        sha.Should().NotBeNull();
        (await rig.OriginAsync("ls-tree", "-r", "--name-only", "main", "--", "deploy/")).Should().Be("deploy/other.yaml");
    }

    [Fact]
    public async Task Commit_AfterAConcurrentPush_IsRebasedOverIt_TheOtherCommitKept()
    {
        await using var rig = await SeededAsync();
        if (rig is null) return;
        var pushedOnce = false;
        rig.Wrap = s => new FaultingSandbox(s, step =>
        {
            if (pushedOnce || step.Args?.Contains("push") != true) return null;
            pushedOnce = true;
            rig.PushMainAsync(new Dictionary<string, string?> { ["deploy/other.yaml"] = "kind: Namespace\nchanged: true\n" }, "another PoC")
                .GetAwaiter().GetResult();
            return null;
        });

        await using var tree = await OpenAsync(rig);
        var sha = await tree.CommitAsync([new RepoFile(File, "kind: Deployment\n")], "poc shop: revision 1", rig.Repo, 3, default);

        (await rig.OriginAsync("rev-parse", "main")).Should().Be(sha);
        (await rig.OriginAsync("show", "main:deploy/other.yaml")).Should().Contain("changed: true");
        (await rig.OriginAsync("show", $"main:{File}")).Should().Be("kind: Deployment");
    }

    // 2026-12-01-d644b: the clone and reads go with the connection's (read) token, the push and its dry run with the target's.
    [Fact]
    public async Task Commit_PushesWithThePushToken_TheCloneWithTheReadToken()
    {
        await using var rig = await SeededAsync();
        if (rig is null) return;
        var tokens = new List<(string Verb, string? Token)>();
        rig.Wrap = s => new FaultingSandbox(s, step =>
        {
            if (step.Args?.FirstOrDefault(a => a is "clone" or "push") is { } verb) tokens.Add((verb, step.Env?.GetValueOrDefault("GIT_TOKEN")));
            return null;
        });
        var read = rig.Repo with { Auth = "read" };
        var push = Application.Services.Pocs.Pipeline.PocTargetRepos.PushAs(read, new PocTargetConfig { Name = "main", GitopsPushSecret = "push" });

        await using var tree = await rig.GitOps(new TokenPerAuth()).OpenAsync(read, Target, [Template, File], default);
        var refused = await tree.PushRefusalAsync(push, default);
        await tree.CommitAsync([new RepoFile(File, "x\n")], "r1", push, 3, default);

        refused.Should().BeNull();
        tokens.Should().Equal(("clone", "token-read"), ("push", "token-push"), ("push", "token-push"));
    }

    [Fact]
    public async Task PushRefusal_ARefusedDryRun_AnswersGitsMessage()
    {
        await using var rig = await SeededAsync();
        if (rig is null) return;
        rig.Wrap = s => new FaultingSandbox(s, step => step.Args?.Contains("--dry-run") == true
            ? FaultingSandbox.Failed(step, "remote: You are not allowed to push code to this project.") : null);

        await using var tree = await OpenAsync(rig);

        (await tree.PushRefusalAsync(rig.Repo, default)).Should().Contain("git push --dry-run failed").And.Contain("not allowed to push");
    }

    private sealed class TokenPerAuth : AgentSmith.Contracts.Services.IGitTokenResolver
    {
        public GitCredential For(RepoConnection repo) => new($"token-{repo.Auth}");
    }

    [Fact]
    public async Task Commit_ARefusedPush_FailsWithGitsMessage()
    {
        await using var rig = await SeededAsync();
        if (rig is null) return;
        rig.Wrap = s => new FaultingSandbox(s, step => step.Args?.Contains("push") == true
            ? FaultingSandbox.Failed(step, "remote: You are not allowed to push code to this project.") : null);

        await using var tree = await OpenAsync(rig);
        var commit = () => tree.CommitAsync([new RepoFile(File, "x\n")], "r1", rig.Repo, 1, default);

        (await commit.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("not allowed to push");
    }
}

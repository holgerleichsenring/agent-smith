using System.Text;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Commit;

/// <summary>
/// 2026-11-23-933dc, real git: a PoC folder is written as one commit — a sparse, no-checkout, blob-less clone holding only
/// that folder, the folder replaced by the files (a removed file deleted, a file a nested .gitignore names kept, the marker
/// not), and a PLAIN push that rebases over a concurrent commit instead of overwriting it. Nothing staged reuses the
/// folder's last commit. 2026-12-01-ebf3a: on the PoC's own branch, cut from main and never merged, carrying main's
/// pipeline file; main is never written.
/// </summary>
public sealed class PocFolderWriteTests
{
    private const string Branch = PocGitRig.Branch;

    [Fact]
    public async Task Write_CommitsOnlyTheFolder_FromASparseClone_OnThePocBranch()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var clones = new List<string>();
        rig.Wrap = s => new FaultingSandbox(s, step => { if (step.Args?.Contains("clone") == true) clones.Add(string.Join(' ', step.Args)); return null; });
        var main = await rig.OriginAsync("rev-parse", "main");

        var sha = await rig.Writer().WriteAsync(new() { Name = "poc-ann" }, rig.Repo, PocGitRig.Spot,
            [File("app.py", "print(1)"), File("static/.gitignore", "*.css\n"), File("static/site.css", "a{}")], "poc todo r1\n\nCo-authored-by: ann", default);

        clones.Should().ContainSingle().Which.Should().Contain("--no-checkout").And.Contain("--sparse").And.Contain("--filter=blob:none");
        Directory.GetFileSystemEntries(rig.Sandboxes[0]).Select(Path.GetFileName).Should().BeEquivalentTo([".git", ".github", "pocs"]);
        Directory.Exists(Path.Combine(rig.Sandboxes[0], PocGitRig.OtherFolder)).Should().BeFalse("only the PoC's folder is in the work tree");
        (await rig.OriginAsync("rev-parse", Branch)).Should().Be(sha);
        (await rig.OriginAsync("rev-parse", "main")).Should().Be(main, "main is never written");
        (await rig.OriginAsync("ls-tree", "-r", "--name-only", Branch, "--", PocGitRig.Folder)).Split('\n')
            .Should().BeEquivalentTo([$"{PocGitRig.Folder}/app.py", $"{PocGitRig.Folder}/static/.gitignore", $"{PocGitRig.Folder}/static/site.css"]);
        (await rig.OriginAsync("show", "-s", "--format=%B", Branch)).Should().Contain("Co-authored-by: ann");
    }

    [Fact]
    public async Task Write_ASecondRevision_DeletesRemovedFiles_AndNothingStagedReusesTheLastCommit()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var writer = rig.Writer();
        await writer.WriteAsync(new() { Name = "poc-ann" }, rig.Repo, PocGitRig.Spot, [File("app.py", "1"), File("old.py", "x")], "r1", default);

        var second = await writer.WriteAsync(new() { Name = "poc-ann" }, rig.Repo, PocGitRig.Spot, [File("app.py", "2")], "r2", default);
        var again = await writer.WriteAsync(new() { Name = "poc-ann" }, rig.Repo, PocGitRig.Spot, [File("app.py", "2")], "r3", default);

        (await rig.OriginAsync("ls-tree", "-r", "--name-only", Branch, "--", PocGitRig.Folder)).Should().Be($"{PocGitRig.Folder}/app.py");
        again.Should().Be(second);
        (await rig.OriginAsync("rev-list", "--count", Branch)).Should().Be("3", "the seed, r1 and r2 — r3 committed nothing");
        (await rig.OriginAsync("rev-list", "--count", "main")).Should().Be("1");
    }

    [Fact]
    public async Task Write_ANewBranchWithNothingStaged_IsStillPushed()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var other = new AgentSmith.Application.Services.Pocs.Commit.PocSourceSpot(PocGitRig.OtherFolder, "poc/main/poc-bob/shop", PocGitRig.Pipeline);

        var sha = await rig.Writer().WriteAsync(new() { Name = "poc-bob" }, rig.Repo, other, [File("app.py", "print('bob')\n")], "r1", default);

        (await rig.OriginAsync("rev-parse", "poc/main/poc-bob/shop")).Should().Be(sha);
        sha.Should().Be(await rig.OriginAsync("rev-parse", "main"), "the folder already matched, so the branch is main's head");
    }

    [Fact]
    public async Task Write_ThePipelineFileChangedOnMain_ReachesTheBranchAtTheNextWrite()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var writer = rig.Writer();
        await writer.WriteAsync(new() { Name = "poc-ann" }, rig.Repo, PocGitRig.Spot, [File("app.py", "1")], "r1", default);
        await rig.PushPipelineAsync("# pipeline v2\n");

        await writer.WriteAsync(new() { Name = "poc-ann" }, rig.Repo, PocGitRig.Spot, [File("app.py", "2")], "r2", default);

        (await rig.OriginAsync("show", $"{Branch}:{PocGitRig.Pipeline}")).Should().Be("# pipeline v2");
        (await rig.OriginAsync("show", $"{Branch}:{PocGitRig.OtherFolder}/app.py")).Should().Be("print('bob')", "the branch was cut from main");
    }

    [Fact]
    public async Task Write_AConcurrentCommitToTheBranch_IsKept_NeverOverwritten()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var writer = rig.Writer();
        await writer.WriteAsync(new() { Name = "poc-ann" }, rig.Repo, PocGitRig.Spot, [File("app.py", "1")], "r1", default);
        var pushedOnce = false;
        rig.Wrap = s => new FaultingSandbox(s, step =>
        {
            if (pushedOnce || step.Args?.Contains("push") != true) return null;
            pushedOnce = true;
            rig.PushToBranchAsync(Branch, "notes.txt", "operator\n").GetAwaiter().GetResult();
            return null;
        });

        var sha = await rig.Writer().WriteAsync(new() { Name = "poc-ann" }, rig.Repo, PocGitRig.Spot, [File("app.py", "2")], "r2", default);

        (await rig.OriginAsync("rev-parse", Branch)).Should().Be(sha);
        (await rig.OriginAsync("show", $"{Branch}:notes.txt")).Should().Be("operator");
        (await rig.OriginAsync("show", "--name-only", "--format=", Branch)).Should().Be($"{PocGitRig.Folder}/app.py");
    }

    [Fact]
    public async Task Write_ASecondRejection_FailsNamingGitsMessage()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        rig.Wrap = s => new FaultingSandbox(s, step => step.Args?.Contains("push") == true
            ? FaultingSandbox.Failed(step, "! [remote rejected] poc (protected branch hook declined)") : null);

        var write = () => rig.Writer().WriteAsync(new() { Name = "poc-ann" }, rig.Repo, PocGitRig.Spot, [File("app.py", "1")], "r1", default);

        (await write.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("protected branch hook declined");
        (await rig.OriginAsync("branch", "--list", Branch)).Should().BeEmpty();
    }

    private static ReferenceSetFile File(string path, string text) => new(path, Encoding.UTF8.GetBytes(text));
}

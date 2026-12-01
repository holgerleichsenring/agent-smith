using System.Text;
using AgentSmith.Application.Services.Pocs.Transfer;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Tests.Pocs.Commit;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a, real git with two origins: a transfer copies a committed PoC folder — at a commit that is not the
/// PoC branch's head — into poc/&lt;key&gt; on poc-transfer/&lt;key&gt; of a product repo cloned blob-less, a binary byte-identical;
/// the product's main is never written; the same commit again writes nothing; a later revision replaces the folder. The
/// folder's text files are read back, a binary is named as left out.
/// </summary>
public sealed class PocTransferCopyTests
{
    private const string Key = "todo";
    private static readonly ResolvedProject PocProject = new() { Name = "poc-ann" };

    [Fact]
    public async Task Copy_AnOlderRevision_LandsOnTheTransferBranch_MainUntouched_BinaryIntact()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var (first, _) = await TwoRevisionsAsync(rig);
        var product = await rig.ProductAsync();
        var main = await rig.ProductGitAsync("rev-parse", "main");

        var (head, read) = await rig.TransferCopy().CopyAsync(PocProject, new(rig.Repo, first, PocGitRig.Folder), product,
            PocTransferSpot.Of(7, Key), "poc todo r1 handed over", default);

        (await rig.ProductGitAsync("rev-parse", "poc-transfer/7-todo")).Should().Be(head);
        (await rig.ProductGitAsync("rev-parse", "main")).Should().Be(main, "the default branch is never written");
        (await rig.ProductGitAsync("ls-tree", "-r", "--name-only", "poc-transfer/7-todo")).Split('\n')
            .Should().BeEquivalentTo(["main.cs", "poc/7-todo/app.py", "poc/7-todo/logo.bin"]);
        (await rig.ProductGitAsync("show", "poc-transfer/7-todo:poc/7-todo/app.py")).Should().Be("print(1)");
        (await rig.ProductGitAsync("rev-parse", "poc-transfer/7-todo:poc/7-todo/logo.bin"))
            .Should().Be(await rig.OriginAsync("rev-parse", $"{first}:{PocGitRig.Folder}/logo.bin"));
        read.Files.Should().ContainSingle(f => f.Path == "app.py" && Encoding.UTF8.GetString(f.Content) == "print(1)");
        read.LeftOut.Should().Equal("logo.bin");
        read.NotRead.Should().BeNull();
    }

    [Fact]
    public async Task Copy_TheSameCommitAgain_WritesNothing_ALaterRevisionReplacesTheFolder()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var (first, second) = await TwoRevisionsAsync(rig);
        var product = await rig.ProductAsync();
        var copy = rig.TransferCopy();
        var spot = PocTransferSpot.Of(7, Key);

        var once = await copy.CopyAsync(PocProject, new(rig.Repo, first, PocGitRig.Folder), product, spot, "r1", default);
        var again = await copy.CopyAsync(PocProject, new(rig.Repo, first, PocGitRig.Folder), product, spot, "r1 again", default);
        var later = await copy.CopyAsync(PocProject, new(rig.Repo, second, PocGitRig.Folder), product, spot, "r2", default);

        again.Sha.Should().Be(once.Sha);
        later.Sha.Should().NotBe(once.Sha);
        (await rig.ProductGitAsync("rev-list", "--count", "poc-transfer/7-todo")).Should().Be("3", "product, r1 and r2");
        (await rig.ProductGitAsync("ls-tree", "-r", "--name-only", "poc-transfer/7-todo", "--", "poc/7-todo")).Should().Be("poc/7-todo/app.py");
    }

    [Fact]
    public async Task Copy_ACommitTheSourceDoesNotHave_FailsNamingIt()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var product = await rig.ProductAsync();
        var missing = new string('a', 40);

        var copying = () => rig.TransferCopy().CopyAsync(PocProject, new(rig.Repo, missing, PocGitRig.Folder), product,
            PocTransferSpot.Of(7, Key), "r1", default);

        (await copying.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain(missing);
        (await rig.ProductGitAsync("branch", "--list", "poc-transfer/7-todo")).Should().BeEmpty();
    }

    // r1 holds app.py and a binary; r2 only app.py — so r1 is not the PoC branch's head.
    private static async Task<(string First, string Second)> TwoRevisionsAsync(PocGitRig rig)
    {
        var writer = rig.Writer();
        var first = await writer.WriteAsync(PocProject, rig.Repo, PocGitRig.Spot,
            [new ReferenceSetFile("app.py", Encoding.UTF8.GetBytes("print(1)")), new ReferenceSetFile("logo.bin", [0, 1, 2, 0, 255])], "r1", default);
        var second = await writer.WriteAsync(PocProject, rig.Repo, PocGitRig.Spot,
            [new ReferenceSetFile("app.py", Encoding.UTF8.GetBytes("print(2)"))], "r2", default);
        return (first, second);
    }
}

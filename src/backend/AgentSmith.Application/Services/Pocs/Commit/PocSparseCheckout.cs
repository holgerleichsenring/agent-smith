using AgentSmith.Application.Services.Handlers;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Pocs.Commit;

/// <summary>
/// 2026-11-23-933dc: a work tree holding ONE folder of the source repo — a no-checkout, sparse, blob-less clone of one
/// branch (the remote's HEAD: 2026-12-01-b518a, a PoC repo from PocTargetRepos carries no configured branch), the sparse set to that folder
/// alone (no-cone, so not even root files are checked out). 2026-12-01-ebf3a: the PoC's own branch is then checked out —
/// fetched when the host holds it (ls-remote's exit code 0), else created at the default head (exit code 2) — with the
/// pipeline file in the sparse set too. Answers the default head and whether the branch existed.
/// </summary>
public sealed class PocSparseCheckout(PocGit git, IGitTokenResolver credentials)
{
    private const int NoMatchingRef = 2; // not a limit: git ls-remote --exit-code's answer for "no such ref"

    public async Task<(string DefaultHead, bool Existed)> OpenAsync(ISandbox sandbox, RepoConnection repo, PocSourceSpot spot, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(spot);
        await git.RunStepAsync(sandbox, $"Cloning '{repo.Name}'",
            CheckoutStepFactory.BuildSparseCloneStep(repo, credentials.For(repo), repo.DefaultBranch, sandbox.WorkDirectory()), ct);
        string[] patterns = spot.PipelinePath is { } pipeline ? [$"/{spot.Folder}/", $"/{pipeline}"] : [$"/{spot.Folder}/"];
        await git.RunAsync(sandbox, $"Narrowing the work tree to '{spot.Folder}'", ["sparse-checkout", "set", "--no-cone", .. patterns], ct);
        var head = await git.RunAsync(sandbox, "Reading the default head", ["rev-parse", "HEAD"], ct);
        var (exit, said) = await git.ExitAsync(sandbox, ["ls-remote", "--exit-code", "origin", $"refs/heads/{spot.Branch}"], ct, repo);
        if (exit == 0)
        {
            await git.RunAsync(sandbox, $"Fetching '{spot.Branch}'", ["fetch", "-q", "origin", $"refs/heads/{spot.Branch}"], ct, repo);
            await git.RunAsync(sandbox, $"Checking out '{spot.Branch}'", ["checkout", "-q", "-B", spot.Branch, "FETCH_HEAD"], ct, repo);
            return (head, true);
        }
        if (exit != NoMatchingRef) throw new InvalidOperationException($"Asking for '{spot.Branch}' failed (exit {exit}): {said}");
        await git.RunAsync(sandbox, $"Cutting '{spot.Branch}' from the default branch", ["checkout", "-q", "-B", spot.Branch], ct, repo);
        return (head, false);
    }
}

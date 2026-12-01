using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-d644a (replaces the host-API reads and writes of c81eb/c81ed/f674): opens a PoC target's GitOps repo for one
/// job — a fresh no-secret sandbox (<see cref="PocGitSandbox"/>), a sparse blob-less clone of the default branch narrowed
/// to <c>paths</c> (a folder ends with '/'), the branch checked out. The clone authenticates with the repo's own
/// credential over git, so the GitOps token needs repository access only, no API scope.
/// </summary>
public sealed class PocGitOpsCheckout(
    PocGitSandbox sandboxes, PocSparseCheckout checkout, PocGit git, ISandboxFileReaderFactory files, PocFolderPush push,
    SandboxGitOperations operations) : IPocGitOpsCheckout
{
    public async Task<IPocGitOpsSession> OpenAsync(RepoConnection repo, PocTargetConfig target, IReadOnlyList<string> paths, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(paths);
        var sandbox = await sandboxes.OpenAsync(new ResolvedProject { Name = $"poc-target-{target.Name}" }, ct);
        try
        {
            await checkout.CloneAsync(sandbox, repo, [.. paths.Select(p => "/" + p.TrimStart('/'))], ct);
            var branch = await git.RunAsync(sandbox, "Reading the default branch", ["rev-parse", "--abbrev-ref", "HEAD"], ct);
            await git.RunAsync(sandbox, $"Checking out '{branch}'", ["checkout", "-q", "-B", branch], ct, repo);
            return new PocGitOpsSession(sandbox, branch, git, files.Create(sandbox), push, operations);
        }
        catch
        {
            await sandbox.DisposeAsync();
            throw;
        }
    }
}

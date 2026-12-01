using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Commit;

/// <summary>
/// 2026-12-01-ebf3a: a PoC branch is never merged, so each of its commits carries the build pipeline file as the default
/// branch holds it now — the host runs the file of the branch it builds, and an Install after the branch was cut would
/// otherwise never reach it. Nothing happens when the default branch holds no such file.
/// </summary>
public sealed class PocPipelineRefresh(PocGit git)
{
    public async Task RefreshAsync(ISandbox sandbox, RepoConnection repo, string defaultHead, string? pipelinePath, CancellationToken ct)
    {
        if (pipelinePath is null) return;
        var held = await git.RunAsync(sandbox, $"Looking for '{pipelinePath}' on the default branch",
            ["ls-tree", "--name-only", defaultHead, "--", pipelinePath], ct);
        if (held.Length == 0) return;
        await git.RunAsync(sandbox, $"Taking '{pipelinePath}' from the default branch", ["checkout", defaultHead, "--", pipelinePath], ct, repo);
        await git.RunAsync(sandbox, $"Staging '{pipelinePath}'", ["add", "-f", "--", pipelinePath], ct);
    }
}

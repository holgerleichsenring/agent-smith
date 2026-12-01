using AgentSmith.Application.Services.Builders;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Commit;

/// <summary>
/// 2026-11-23-933dc: writes ONE folder of a repository as one commit — a fresh sandbox of the generic git image (no project
/// secrets), a sparse clone of that folder only, the folder replaced by the given files, and a plain push with one rebase
/// retry. When the folder already equals the files nothing is committed and the last commit touching the folder is the
/// answer. 2026-12-01-ebf3a: the commit lands on the PoC's own branch (<see cref="PocSourceSpot"/>), cut from the default
/// branch when it is new, and carries the default branch's build pipeline file; a new branch is pushed even when its
/// folder already matched.
/// </summary>
public sealed class PocFolderWrite(
    ISandboxFactory factory, SandboxSpecBuilder specs, IRunContextAccessor runContext, PocSparseCheckout checkout,
    PocFolderReplace replace, PocPipelineRefresh refresh, PocFolderPush push, SandboxGitOperations operations)
{
    public async Task<string> WriteAsync(
        ResolvedProject project, RepoConnection repo, PocSourceSpot spot, IReadOnlyList<ReferenceSetFile> files, string message,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(spot);
        var spec = specs.Build(project, language: null, pipelineName: null) with
        {
            Secrets = ResolvedSandboxSecrets.Empty, NoPackageCaches = true, RunId = runContext.CurrentRunId,
        };
        await using var sandbox = await factory.CreateAsync(spec, ct);
        var (defaultHead, existed) = await checkout.OpenAsync(sandbox, repo, spot, ct);
        await replace.ReplaceAsync(sandbox, spot.Folder, files, ct);
        await refresh.RefreshAsync(sandbox, repo, defaultHead, spot.PipelinePath, ct);
        if (await operations.HasStagedChangesAsync(sandbox, ct))
            return await push.CommitAndPushAsync(sandbox, repo, spot.Branch, message, ct);
        if (!existed) return await push.PushBranchAsync(sandbox, repo, spot.Branch, ct);
        var last = await operations.GetLastCommitForPathAsync(sandbox, spot.Folder, ct);
        return last.Length > 0 ? last : throw new InvalidOperationException($"'{spot.Folder}' holds nothing to commit and has no commit yet");
    }
}

using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Scan;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-23-933dc: commits a revision that passed the code scan (or was overruled) into its PoC's folder of the
/// target's source repo, on the default branch, and publishes the sha under ContextKeys.PocSourceCommitSha. A revision
/// that is not the PoC's latest is never written (a retried old upload would put old files back); a revision already
/// committed reuses its sha without a clone. 2026-12-01-ebf3a: on the PoC's own branch of its target's source repo
/// (<see cref="PocBranch"/>), never the default branch, and no longer the project's first repo.
/// </summary>
public sealed class PocSourceCommitHandler(
    IPocScanStore store, PocRevisionFiles revisionFiles, PocFolderWrite folders, PocsConfigSource config, PocTargetRepos repos,
    ILogger<PocSourceCommitHandler> logger)
    : ICommandHandler<PocSourceCommitContext>
{
    public async Task<CommandResult> ExecuteAsync(PocSourceCommitContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Seeds is not { PocId: { } pocId, Revision: { } revision }
            || await store.ReadAsync(pocId, revision, cancellationToken) is not { } subject)
            return CommandResult.Fail("A poc-deploy run's commit needs the PoC and revision it was seeded with; none was found.");
        if (!PassedCodeScan(subject) || subject.VerdictJson is null)
            return CommandResult.Fail($"Revision {revision} of '{subject.PocName}' did not pass the code scan; nothing is committed.");
        if (!subject.IsLatest)
            return CommandResult.Fail($"Revision {revision} is older than r{subject.LatestRevision} of '{subject.PocName}'; nothing is committed.");
        if (subject.CommitSha is { } committed) return Published(context, committed, $"Revision {revision} was committed earlier as {committed}.");
        var all = config.All();
        if (all.Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, subject.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return CommandResult.Fail($"'{subject.PocName}' names the target '{subject.Target}', which pocs.targets no longer holds.");
        var (repo, unresolved) = repos.Source(all, target); // 2026-12-01-ebf3a, stamped with pocs.machine (2026-11-25-0873)
        if (repo is null) return CommandResult.Fail($"Nothing was committed: {unresolved}.");
        var spot = new PocSourceSpot(subject.Folder, subject.Branch, PocPipelineTemplate.PathOf(repo.Type, target.Root));
        return await CommitAsync(context, subject, repo, spot, cancellationToken);
    }

    private async Task<CommandResult> CommitAsync(
        PocSourceCommitContext context, PocScanSubject subject, AgentSmith.Contracts.Models.Configuration.RepoConnection repo,
        PocSourceSpot spot, CancellationToken ct)
    {
        var (files, unreadable) = await revisionFiles.ReadAsync(subject, ct);
        if (unreadable is not null) return CommandResult.Fail($"Nothing was committed: {unreadable}.");
        var message = $"poc {subject.PocName} r{subject.Revision}\n\nCo-authored-by: {context.Seeds.Actor ?? "unknown"}";
        try
        {
            var sha = await folders.WriteAsync(context.Project, repo, spot, files, message, ct);
            await store.RecordCommitAsync(subject.PocId, subject.Revision, sha, ct);
            return Published(context, sha, $"Revision {subject.Revision} of '{subject.PocName}' is commit {sha} in {repo.Name}:{subject.Folder} on {spot.Branch}.");
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(ex, "Committing revision {Revision} of PoC {PocId} failed", subject.Revision, subject.PocId);
            return CommandResult.Fail($"Revision {subject.Revision} of '{subject.PocName}' could not be committed to {repo.Name}: {ex.Message}");
        }
    }

    // 2026-11-23-933dd: built, or blocked only at the image stage, it passed the code scan and was committed before.
    private static bool PassedCodeScan(PocScanSubject subject) =>
        subject.RevisionState is PocRevisionStates.Validated or PocRevisionStates.Overruled or PocRevisionStates.Built
        || (subject.RevisionState == PocRevisionStates.Blocked && subject.BlockedStage == PocScanStages.Image);

    private static CommandResult Published(PocSourceCommitContext context, string sha, string message)
    {
        context.Pipeline.Set(ContextKeys.PocSourceCommitSha, sha);
        return CommandResult.Ok(message);
    }
}

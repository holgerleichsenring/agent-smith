using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Build;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-23-933dd: the last step of a poc-deploy run — the source repo host's pipeline builds the committed revision,
/// scans the image with Trivy and pushes it; codeably starts it, follows it and reads the outcome back
/// (<see cref="PocBuildRun"/>). A revision built earlier keeps its digest; one blocked at the image stage stays blocked
/// unless the run is an overrule, which lifts its vulnerability blocks and builds afresh. 2026-12-01-ebf3a: the target's
/// source repo (no longer the project's first repo) builds the PoC's branch.
/// </summary>
public sealed class PocPipelineBuildHandler(
    IPocScanStore store, PocsConfigSource config, PocBuildOverrule overrule, PocBuildRun build, PocTargetRepos repos,
    ILogger<PocPipelineBuildHandler> logger) : ICommandHandler<PocPipelineBuildContext>
{
    public async Task<CommandResult> ExecuteAsync(PocPipelineBuildContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Seeds is not { PocId: { } pocId, Revision: { } revision }
            || await store.ReadAsync(pocId, revision, cancellationToken) is not { } subject)
            return CommandResult.Fail("A poc-deploy run's build needs the PoC and revision it was seeded with; none was found.");
        if (PocBuildSettled.Of(subject, context.Seeds.Overrule, context.Pipeline) is { } settled) return settled;
        if (subject.BlockedStage == PocScanStages.Image)
        {
            var (applied, refused) = await overrule.ApplyAsync(subject, context.Seeds.OverruleIds, cancellationToken);
            if (applied is null) return CommandResult.Fail(refused!);
            subject = applied;
        }
        return await BuildAsync(context, subject, cancellationToken);
    }

    private async Task<CommandResult> BuildAsync(PocPipelineBuildContext context, PocScanSubject subject, CancellationToken ct)
    {
        var all = config.All();
        var pocs = all.Pocs;
        if (pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, subject.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return CommandResult.Fail($"'{subject.PocName}' names the target '{subject.Target}', which pocs.targets no longer holds.");
        if (subject.CommitSha is not { } sha) return CommandResult.Fail($"Revision {subject.Revision} of '{subject.PocName}' is not committed; nothing is built.");
        var (repo, unresolved) = repos.Source(all, target); // 2026-12-01-ebf3a, stamped with pocs.machine (2026-11-25-0873)
        if (repo is null) return CommandResult.Fail($"Revision {subject.Revision} of '{subject.PocName}' was not built: {unresolved}.");
        try
        {
            return await build.RunAsync(new PocBuildJob(context, subject, target, pocs.Scan, repo, sha), ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Building revision {Revision} of PoC {PocId} failed", subject.Revision, subject.PocId);
            return CommandResult.Fail($"Revision {subject.Revision} of '{subject.PocName}' was not built: {ex.Message}");
        }
    }
}

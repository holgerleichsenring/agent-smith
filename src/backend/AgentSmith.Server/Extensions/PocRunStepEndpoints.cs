using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Events;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-01-9351b: a PoC's run steps and a step's events, read through the PoC — so its owner and co-makers read the
/// story, the rollout page and the revision page without any grant in the project the run ran in. The run must belong to
/// the PoC (a revision, an audit entry or its last run names it), else the empty 404; the answers are the run routes' own.
/// </summary>
internal static class PocRunStepEndpoints
{
    internal static RouteGroupBuilder MapPocRunStepEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/pocs/{pocId:long}/runs/{runId}/steps", StepsAsync).Needs(Permissions.PocsRead).InProject(ProjectFrom.Poc);
        pocs.MapGet("/pocs/{pocId:long}/runs/{runId}/steps/{stepIndex:int}/events", EventsAsync)
            .Needs(Permissions.PocsRead).InProject(ProjectFrom.Poc);
        return pocs;
    }

    internal static async Task<IResult> StepsAsync(
        long pocId, string runId, PocRepository pocs, RunStepsReader steps, CancellationToken cancellationToken) =>
        await pocs.NamesRunAsync(pocId, runId, cancellationToken)
            ? await RunStepQueryEndpoints.GetRunStepsAsync(runId, steps, cancellationToken) : Results.NotFound();

    internal static async Task<IResult> EventsAsync(
        long pocId, string runId, int stepIndex, long? sinceSeq, long? beforeSeq, int? limit, PocRepository pocs,
        TrailReader trailReader, StepSubAgentLifecycleReader lifecycle, CancellationToken cancellationToken) =>
        await pocs.NamesRunAsync(pocId, runId, cancellationToken)
            ? await RunStepQueryEndpoints.GetRunStepEventsAsync(runId, stepIndex, sinceSeq, beforeSeq, limit, trailReader, lifecycle,
                cancellationToken)
            : Results.NotFound();
}

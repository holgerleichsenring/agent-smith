using AgentSmith.Server.Services.Events;
using AgentSmith.Server.Services.SpecDialog;
using Microsoft.AspNetCore.SignalR;

namespace AgentSmith.Server.Hubs;

/// <summary>
/// Dashboard fan-out hub. The Subscribe methods route clients into the overview /
/// per-run / per-sandbox / per-spec-dialog SignalR groups. On SubscribeOverview /
/// SubscribeRun we replay the retained stream window before live tail
/// starts; the MAXLEN=10000 bound is part of the contract — clients see
/// the oldest retained event as the start of their visible history.
/// </summary>
public sealed class JobsHub(
    OverviewSubscription overview, // 2026-10-15-4a4dc: which overview groups, and the rollup
    SandboxExpansionRegistry expansionRegistry,
    TrailReader trailReader,
    SystemBacklogReader systemBacklog,
    SpecDialogOwnership dialogOwnership, FiledWorkWatch filedWork) : Hub
{
    // p0246f: the run list + detail are served from the DB system-of-record over
    // REST (GET /api/runs, RunQueryEndpoints) — survives a process restart AND a
    // Redis flush. This hub now carries only the live transport: the per-run
    // event stream, the system feed, sandbox expansion, and the RunsChanged nudge
    // that tells the dashboard to refetch. 2026-11-29-c7c2a: result, plan, spec and
    // analysis markdown are read over GET /api/runs/{runId}/documents/{name}.
    public Task SubscribeOverview() => overview.JoinAsync(Context, Groups, Clients.Caller);

    /// <summary>
    /// p0173a / p0248: subscribes the caller to the system-level event group and seeds the
    /// recent tail in a SINGLE "SystemBacklog" batch before the live tail starts. Sending
    /// the backfill as one array (not one "SystemEvent" message per entry) means the
    /// dashboard renders it in one paint instead of visibly stepping through the events one
    /// by one.
    /// </summary>
    public async Task SubscribeSystem()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.System);
        await Clients.Caller.SendAsync("SystemBacklog", await systemBacklog.ReadAsync());
    }

    /// <summary>
    /// 2026-09-15-9033: joins the caller to the group their spec dialog is delivered
    /// through. A dialog id is minted by the browser and is therefore no boundary at all —
    /// on Slack the channel supplied one — so the session's OWNER is checked here. The
    /// method's permission says a caller may hold spec dialogs; it does not say which one,
    /// and this is the surface that files real tickets.
    /// </summary>
    public async Task SubscribeSpecDialog(string dialogId)
    {
        var owner = dialogOwnership.OwnerOf(Context.User);
        if (!await dialogOwnership.MayWatchAsync(dialogId, owner, Context.ConnectionAborted))
            throw new HubException($"Spec dialog '{dialogId}' belongs to another principal.");
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.SpecDialog(dialogId));
    }

    public Task WatchFiledWork(string dialogId) => filedWork.WatchAsync(Context, dialogId);

    public async Task SubscribeRun(string runId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Run(runId));
        // p0291: replay the structural rail from the Redis stream MINUS SandboxOutput
        // (the stdout flood the broadcaster routes to the sandbox group, never the
        // rail). Redis is per-event, so this is real-time and complete even mid-run —
        // p0288's DB-only replay was batched and dropped just-emitted steps from a
        // live run's rail. Falls back to the durable DB trail when Redis is gone.
        foreach (var runEvent in await trailReader.ReadStructuralTrailAsync(runId))
            await Clients.Caller.SendAsync("RunEvent", runEvent);
    }

    public async Task ExpandSandbox(string runId, string repo)
    {
        expansionRegistry.Expand(runId, repo);
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroups.Sandbox(runId, repo));
    }

    public async Task CollapseSandbox(string runId, string repo)
    {
        expansionRegistry.Collapse(runId, repo);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, HubGroups.Sandbox(runId, repo));
    }

    /// <summary>
    /// p0169h: returns the FULL retained event window for a run. Bounded by
    /// MAXLEN=10000 in the publisher — clients see the oldest retained event
    /// as the start of their visible history (same contract as SubscribeRun).
    /// </summary>
    public Task<IReadOnlyList<object>> GetTrail(string runId) =>
        trailReader.ReadAllAsync(runId);

    /// <summary>
    /// p0169h: paginated trail retrieval. <paramref name="fromId"/> is the
    /// stream entry id returned in the previous page's NextCursor; pass
    /// <c>"-"</c> (or null) for the first page. <paramref name="count"/>
    /// clamps to [1, 2000].
    /// </summary>
    public Task<TrailPage> GetTrailPage(string runId, string? fromId, int? count) =>
        trailReader.ReadPageAsync(runId, fromId, count);
}

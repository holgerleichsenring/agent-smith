using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs;

/// <summary>
/// 2026-11-23-933da: the PoCs page's answer, read from one configuration load. 2026-12-01-9351b: a maker's rows are the PoCs
/// they own or co-make; an installation-wide reader, pocs.admin or an unenforced installation reads those of the projects
/// it sees (<see cref="CallerProjectScope"/>). 2026-12-01-b518b: each with the state a
/// person is shown and its last run's failure.
/// </summary>
internal sealed class PocListReader(
    CallerProjectScope scopes, ProjectAccess access, PocRepository pocs, TicketProjects projects, PocAuditRepository audit,
    Lifetime.PocLifetimeViews lifetimes, PocLifetimeRunRepository runs, PocActAccess acts)
{
    private static readonly string[] Write = [Permissions.PocsWrite];
    private static readonly string[] Read = [Permissions.RunsRead];

    public async Task<PocListAnswer> ReadAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var config = projects.Config();
        var me = SpecDialogOwnership.PrincipalOf(user);
        var rows = await RowsAsync(user, me, config, ct);
        var latest = await pocs.LatestRevisionsAsync([.. rows.Select(p => p.Id)], ct);
        var expired = await audit.LatestAsync([.. rows.Select(p => p.Id)], AgentSmith.Contracts.Pocs.PocActs.Expired, ct); // 2026-11-23-c81ee
        var last = await runs.RunsAsync([.. rows.Select(p => p.LastRunId).OfType<string>()], ct); // 2026-12-01-b518b
        var running = await pocs.RunningRolloutsAsync([.. rows.Select(p => p.Id)], ct); // 2026-12-02-d5ff
        var mayImport = !access.Enforcing || access.HoldsEverywhere(user, Write);
        return new PocListAnswer(
            [.. rows.Select(poc => Item(poc, config.Pocs, LastOf(poc, last), running.GetValueOrDefault(poc.Id)) with
            {
                SharedWithYou = poc.IsCoMaker(me), // 2026-12-01-9351b
                LatestRevision = latest.TryGetValue(poc.Id, out var n) ? n : null,
                Lifetime = lifetimes.Of(user, poc, config.Pocs, expired.TryGetValue(poc.Id, out var at) ? at : null),
            })], mayImport,
            [.. config.Pocs.Targets.Select(t => new PocTargetView(t.Name, t.SourceRepo, t.Root))]);
    }

    // 2026-12-01-9351b: an installation-wide reader (runs.read globally), pocs.admin or an unenforced installation reads the
    // PoCs of the projects it sees, as before; everyone else exactly the PoCs they own or co-make — never by a binding.
    private async Task<IReadOnlyList<Poc>> RowsAsync(ClaimsPrincipal user, string me, AgentSmithConfig config, CancellationToken ct) =>
        acts.IsAdmin(user) ? await pocs.ListAsync(ProjectScope.Everything, ct)
        : access.HoldsEverywhere(user, Read) ? await pocs.ListAsync(scopes.For(user, Permissions.RunsRead, config.Projects.Keys), ct)
        : await pocs.ListOfMakerAsync(me, ct);

    private static PocLastRun? LastOf(Poc poc, IReadOnlyDictionary<string, PocLastRun> last) =>
        poc.LastRunId is { } id && last.TryGetValue(id, out var run) ? run : null;

    // 2026-12-01-b518b: the state shown (PocStates.Shown) and the last run's failure.
    private static PocListItem Item(Poc poc, PocsConfig pocs, PocLastRun? last, PocRunningRollout? running)
    {
        var host = pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase))
            ?.HostOf(poc.Address); // 2026-12-01-b518d
        return new PocListItem(poc.Id, poc.Name, poc.Project, poc.Target, host, PocStates.Shown(poc.State, last, running), poc.OwnerName,
            poc.LastRunId)
        {
            LastFailure = PocLastFailureView.Map(last),
            ImageVersion = poc.ImageSetId, // 2026-12-01-b518c
            Title = poc.Title, Address = poc.Address, // 2026-12-01-b518d
            Url = poc.State == PocStates.Ready ? PocRunningRollout.UrlOf(host, running) : null, // 2026-12-01-7cfbc, as the detail
        };
    }
}

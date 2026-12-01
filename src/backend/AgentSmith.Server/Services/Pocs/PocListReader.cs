using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs;

/// <summary>
/// 2026-11-23-933da: the PoCs page's answer. The rows are those of the projects the caller reads runs in
/// (<see cref="CallerProjectScope"/>: every project when nothing is enforced, a global reader all but the hidden
/// installation, a poc- binding its own project), read from one configuration load. 2026-12-01-b518b: each with the state a
/// person is shown and its last run's failure.
/// </summary>
internal sealed class PocListReader(
    CallerProjectScope scopes, ProjectAccess access, PocRepository pocs, TicketProjects projects, PocAuditRepository audit,
    Lifetime.PocLifetimeViews lifetimes, PocLifetimeRunRepository runs)
{
    private static readonly string[] Write = [Permissions.PocsWrite];

    public async Task<PocListAnswer> ReadAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var config = projects.Config();
        var scope = scopes.For(user, Permissions.RunsRead, config.Projects.Keys);
        var rows = await pocs.ListAsync(scope, ct);
        var latest = await pocs.LatestRevisionsAsync([.. rows.Select(p => p.Id)], ct);
        var expired = await audit.LatestAsync([.. rows.Select(p => p.Id)], AgentSmith.Contracts.Pocs.PocActs.Expired, ct); // 2026-11-23-c81ee
        var last = await runs.RunsAsync([.. rows.Select(p => p.LastRunId).OfType<string>()], ct); // 2026-12-01-b518b
        var mayImport = !access.Enforcing || access.HoldsEverywhere(user, Write);
        return new PocListAnswer(
            [.. rows.Select(poc => Item(poc, config.Pocs, LastOf(poc, last)) with
            {
                LatestRevision = latest.TryGetValue(poc.Id, out var n) ? n : null,
                Lifetime = lifetimes.Of(user, poc, config.Pocs, expired.TryGetValue(poc.Id, out var at) ? at : null),
            })], mayImport,
            [.. config.Pocs.Targets.Select(t => new PocTargetView(t.Name, t.SourceRepo, t.Root))]);
    }

    private static PocLastRun? LastOf(Poc poc, IReadOnlyDictionary<string, PocLastRun> last) =>
        poc.LastRunId is { } id && last.TryGetValue(id, out var run) ? run : null;

    // 2026-12-01-b518b: the state shown (PocStates.Shown) and the last run's failure.
    private static PocListItem Item(Poc poc, PocsConfig pocs, PocLastRun? last)
    {
        var pattern = pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase))
            ?.DomainPattern;
        var host = string.IsNullOrWhiteSpace(pattern) ? null : pattern.Replace("{app}", poc.Name, StringComparison.Ordinal);
        return new PocListItem(poc.Id, poc.Name, poc.Project, poc.Target, host, PocStates.Shown(poc.State, poc.Revision, last), poc.OwnerName,
            poc.LastRunId)
        {
            LastFailure = PocLastFailureView.Map(last),
            ImageVersion = poc.ImageSetId, // 2026-12-01-b518c
            Url = poc.State == PocStates.Ready && host is not null ? $"https://{host}" : null, // 2026-12-01-7cfbc, as the detail
        };
    }
}

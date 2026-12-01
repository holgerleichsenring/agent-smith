using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: the projects a PoC can be handed to — configured projects the caller may start a conversation in,
/// without the installation scope and without the poc- projects of PoCs — with their repos; and the check of a chosen
/// project and repo, which names the repo when the project has one and asks for it when it has several.
/// </summary>
internal sealed class PocTransferTargets(TicketProjects projects, PocTransferAccess access, IPocProjects pocProjects)
{
    public async Task<IReadOnlyList<PocTransferTarget>> ListAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var targets = new List<PocTransferTarget>();
        foreach (var (name, project) in projects.All().OrderBy(p => p.Key, ConfigNames.Comparer))
            if (access.MayStartIn(user, name) && await IsTargetAsync(name, ct))
                targets.Add(new PocTransferTarget(name, [.. project.Repos.Select(r => r.Name)]));
        return targets;
    }

    /// <summary>The project and the one repo the transfer goes to, or why the project or repo cannot take it.</summary>
    public async Task<(PocTransferTarget? Choice, PocRefusal? Refusal)> ChooseAsync(ClaimsPrincipal user, string? project, string? repo, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(project) || projects.Of(project) is not { } resolved || !await IsTargetAsync(resolved.Name, ct))
            return (null, PocRefusal.BadRequest($"'{project}' is no project a PoC can be handed to; pick one of the configured projects."));
        if (!access.MayStartIn(user, resolved.Name))
            return (null, new PocRefusal(StatusCodes.Status403Forbidden, $"You may not start a conversation in '{resolved.Name}' (dialog.write), so you cannot hand a PoC to it."));
        var names = resolved.Repos.Select(r => r.Name).ToList();
        if (string.IsNullOrWhiteSpace(repo))
            return names.Count == 1 ? (new(resolved.Name, [names[0]]), null)
                : (null, PocRefusal.BadRequest(names.Count == 0 ? $"'{resolved.Name}' has no repo to copy the PoC into."
                    : $"'{resolved.Name}' has {names.Count} repos ({string.Join(", ", names)}); say which one the PoC's code goes to."));
        var named = names.FirstOrDefault(n => string.Equals(n, repo, StringComparison.OrdinalIgnoreCase));
        return named is null ? (null, PocRefusal.BadRequest($"'{resolved.Name}' has no repo '{repo}'.")) : (new(resolved.Name, [named]), null);
    }

    private async Task<bool> IsTargetAsync(string name, CancellationToken ct) =>
        !InstallationScope.Is(name)
        && !(name.StartsWith(IPocProjects.Prefix, StringComparison.OrdinalIgnoreCase) && await pocProjects.IsAsync(name, ct));
}

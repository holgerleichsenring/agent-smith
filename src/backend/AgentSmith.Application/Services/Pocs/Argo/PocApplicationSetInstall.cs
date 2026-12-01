using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Argo;

/// <summary>
/// 2026-11-23-c81ec: the ApplicationSet part of poc-target-install — renders the target's ApplicationSet at the GitOps
/// repo's default branch (2026-12-01-ebf3a), reads the stored one, and writes nothing when the compared subset is equal ('unchanged'),
/// else upserts it through the Argo CD API (create with upsert=true, Argo CD 2.8). Its sentence says which.
/// 2026-11-30-c7d6: a target without argo, or with argo.install_application_set false, installs none and says why.
/// </summary>
public sealed class PocApplicationSetInstall(
    IArgoCdClientFactory argos, ISourceProviderFactory sources, PocApplicationSet render, PocApplicationSetMatch match,
    ILogger<PocApplicationSetInstall> logger)
{
    public async Task<(bool Installed, string Sentence)> InstallAsync(RepoConnection repo, PocTargetConfig target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Argo is not { } argo)
            return (true, $"No ApplicationSet was installed: {PocArgoConfig.Key} of target '{target.Name}' is not set.");
        if (!argo.InstallApplicationSet)
            return (true, $"No ApplicationSet was installed: {PocArgoConfig.Key}.install_application_set of target '{target.Name}' is "
                + $"false, so the deploy folders under {target.DeployRoot}/ are deployed by the cluster's own Applications.");
        var name = argo.ApplicationSetName(target.Name);
        try
        {
            var branch = await sources.Create(repo).GetDefaultBranchAsync(ct);
            var wanted = render.Render(target, argo, branch.Value);
            var client = argos.Create(argo);
            var stored = await client.GetApplicationSetAsync(name, ct);
            if (match.Holds(wanted, stored)) return (true, $"The ApplicationSet {name} on Argo CD {argo.Url} is unchanged.");
            await client.UpsertApplicationSetAsync(wanted, ct);
            return (true, $"The ApplicationSet {name} on Argo CD {argo.Url} is {(stored is null ? "created" : "updated")}.");
        }
        catch (ArgoCdException ex)
        {
            logger.LogWarning(ex, "The ApplicationSet {Name} of target {Target} was not installed", name, target.Name);
            return (false, $"The ApplicationSet {name} was not installed: {ex.Message}.");
        }
    }
}

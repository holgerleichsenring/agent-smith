namespace AgentSmith.Contracts.Providers;

/// <summary>
/// 2026-11-23-c81ec: one PoC target's Argo CD, read through its API with an AppProject role token. Reads and a refresh
/// only (2026-12-01-f674: the ApplicationSet upsert is retired) — never a sync, rollback or delete call: Argo's automated sync applies what the GitOps
/// commit put on the branch. A call that cannot be answered throws <see cref="Exceptions.ArgoCdException"/>.
/// </summary>
public interface IArgoCdClient
{
    /// <summary>Whether Argo CD is reachable and takes the token, and how long the token still holds.</summary>
    Task<ArgoProbe> ProbeAsync(CancellationToken cancellationToken);

    /// <summary>The Application's sync, health and last operation, or null when Argo CD knows none of that name.</summary>
    Task<ArgoApplicationState?> GetApplicationAsync(string name, CancellationToken cancellationToken);

    /// <summary>Asks Argo CD to compare the Application with its source now (refresh=normal); null when it knows none.</summary>
    Task<ArgoApplicationState?> RefreshAsync(string name, CancellationToken cancellationToken);

    /// <summary>2026-11-30-c7d6: every live Deployment the Application tracks (its status.resources of kind Deployment),
    /// empty when it holds none or Argo CD knows no Application of that name.</summary>
    Task<IReadOnlyList<ArgoLiveDeployment>> GetLiveDeploymentsAsync(string application, CancellationToken cancellationToken);
}

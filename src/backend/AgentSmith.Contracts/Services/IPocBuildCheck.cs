using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-12-01-ebf3b: the build section's status of a saved PoC target — the pipeline file Install wrote into the source
/// repo and, on Azure DevOps, the pipeline definition running it and its push variables. Read-only; stops at the first
/// failure.
/// </summary>
public interface IPocBuildCheck
{
    Task<DraftCheckReport> RunAsync(PocBuildCheckRequest request, CancellationToken cancellationToken);
}

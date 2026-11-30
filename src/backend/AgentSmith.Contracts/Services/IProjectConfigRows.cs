namespace AgentSmith.Contracts.Services;

/// <summary>2026-11-30-9f35a: the config row id (ConfigEntities.Id) a configured project's name keys — the id its own
/// secrets are scoped by; null when no such project has a row (or no relational store is configured).</summary>
public interface IProjectConfigRows
{
    Task<long?> IdOfAsync(string project, CancellationToken ct);
}

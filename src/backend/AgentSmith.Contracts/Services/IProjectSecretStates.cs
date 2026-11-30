using AgentSmith.Contracts.Models;

namespace AgentSmith.Contracts.Services;

/// <summary>2026-11-30-9f35d: whether a project's own scope holds a name, read from the store (the database), so every
/// replica agrees at once; null when the project has no config row or holds no such name. Never a value.</summary>
public interface IProjectSecretStates
{
    Task<StoredSecretState?> StateAsync(string project, string name, CancellationToken ct);
}

using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>2026-11-30-9f35d: without a relational store no project holds a secret.</summary>
public sealed class NoProjectSecretStates : IProjectSecretStates
{
    public Task<StoredSecretState?> StateAsync(string project, string name, CancellationToken ct) => Task.FromResult<StoredSecretState?>(null);
}

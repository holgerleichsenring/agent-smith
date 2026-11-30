using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Sandbox;

/// <summary>2026-11-30-9f35b: wraps a run's command sandbox in <see cref="StoredSecretEnvSandbox"/> for the project's
/// <c>${NAME}</c> bindings — the one place both the run's workspace and a work clone take it from.</summary>
public sealed class StoredSecretEnv(ISecretValues values)
{
    public ISandbox Wrap(ISandbox inner, ResolvedSandboxSecrets? secrets, string project) =>
        new StoredSecretEnvSandbox(inner, secrets?.Stored ?? [], project, values, secrets?.RepoEnv);
}

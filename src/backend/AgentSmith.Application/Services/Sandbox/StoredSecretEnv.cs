using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Sandbox;

/// <summary>2026-11-30-9f35b: wraps a run's command sandbox in <see cref="StoredSecretEnvSandbox"/> for the project's
/// <c>${NAME}</c> bindings — the one place both the run's workspace and a work clone take it from. 2026-11-30-9f35d: and
/// for the names the run asked for by a secret question (<paramref name="asked"/>), each under its own name; a declared
/// binding of the same variable wins.</summary>
public sealed class StoredSecretEnv(ISecretValues values)
{
    public ISandbox Wrap(ISandbox inner, ResolvedSandboxSecrets? secrets, string project, IReadOnlyList<string>? asked = null)
    {
        var declared = secrets?.Stored ?? [];
        var bindings = declared.Concat((asked ?? []).Where(name => declared.All(b => b.EnvName != name))
            .Select(name => new StoredSecretBinding(name, name, ProjectOnly: true))).ToList();
        return new StoredSecretEnvSandbox(inner, bindings, project, values, secrets?.RepoEnv);
    }
}

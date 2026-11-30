namespace AgentSmith.Contracts.Sandbox;

/// <summary>
/// 2026-11-30-9f35b: a sandbox variable whose value is a stored secret (<c>${NAME}</c> in sandbox.secrets), never in the
/// pod spec: each Run step is stamped with the project's value of <paramref name="SecretName"/> (else the installation's)
/// when it is sent. <paramref name="Repository"/> names the one repository whose commands receive it; null is project-wide.
/// </summary>
/// 2026-11-30-9f35d: <paramref name="ProjectOnly"/> marks a name the run asked for by a secret question — only the project's own
/// value is delivered for it, never an installation value of the same name.
public sealed record StoredSecretBinding(string EnvName, string SecretName, string? Repository = null, bool ProjectOnly = false);

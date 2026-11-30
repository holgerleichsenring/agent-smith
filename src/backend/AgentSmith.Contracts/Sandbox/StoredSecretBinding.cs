namespace AgentSmith.Contracts.Sandbox;

/// <summary>
/// 2026-11-30-9f35b: a sandbox variable whose value is a stored secret (<c>${NAME}</c> in sandbox.secrets), never in the
/// pod spec: each Run step is stamped with the project's value of <paramref name="SecretName"/> (else the installation's)
/// when it is sent. <paramref name="Repository"/> names the one repository whose commands receive it; null is project-wide.
/// </summary>
public sealed record StoredSecretBinding(string EnvName, string SecretName, string? Repository = null);

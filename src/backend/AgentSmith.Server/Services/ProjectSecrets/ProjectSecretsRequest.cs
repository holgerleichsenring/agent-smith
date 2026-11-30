namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: what PUT /api/projects/{name}/secrets posts — the values to set and the names to delete.</summary>
internal sealed record ProjectSecretsRequest(IReadOnlyList<ProjectSecretInput>? Set, IReadOnlyList<string>? Delete);

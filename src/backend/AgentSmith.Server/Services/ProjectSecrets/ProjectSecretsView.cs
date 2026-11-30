namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: GET /api/projects/{name}/secrets — the names a project stores, never a value.</summary>
internal sealed record ProjectSecretsView(IReadOnlyList<ProjectSecretStateView> Secrets);

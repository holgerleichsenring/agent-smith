namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: GET /api/projects/{name}/secrets — the names a project stores, never a value. 2026-11-30-9f35b:
/// and every place of the project that names a secret, with where its value comes from.</summary>
internal sealed record ProjectSecretsView(IReadOnlyList<ProjectSecretStateView> Secrets, IReadOnlyList<ProjectSecretReferenceView> References);

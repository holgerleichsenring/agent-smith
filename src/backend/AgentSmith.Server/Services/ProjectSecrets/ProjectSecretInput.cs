namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: one name to set, as PUT /api/projects/{name}/secrets posts it. Its text names no value.</summary>
internal sealed record ProjectSecretInput(string? Name, string? Value)
{
    public override string ToString() => $"{Name} (set)";
}

namespace AgentSmith.Contracts.Models;

/// <summary>2026-11-30-9f35a: a project-secrets run's seed — the project's config row, what to set and delete, and the
/// person the route let write them. In memory only; its text names names and operations, never a value.</summary>
public sealed record ProjectSecretWrite(long ProjectEntityId, IReadOnlyList<ProjectSecretEntry> Entries, string Person)
{
    public override string ToString() => $"project {ProjectEntityId}: {string.Join(", ", Entries)} by {Person}";
}

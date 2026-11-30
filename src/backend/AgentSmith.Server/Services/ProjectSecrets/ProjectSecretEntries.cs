using AgentSmith.Contracts.Models;

namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: a posted write as entries — each value into a redacting holder at once, then the deletes.</summary>
internal sealed class ProjectSecretEntries
{
    public IReadOnlyList<ProjectSecretEntry> Of(ProjectSecretsRequest? request) =>
    [
        .. (request?.Set ?? []).Select(s => new ProjectSecretEntry(s?.Name ?? string.Empty, new SecretInput(s?.Value ?? string.Empty))),
        .. (request?.Delete ?? []).Select(name => new ProjectSecretEntry(name ?? string.Empty, null)),
    ];
}

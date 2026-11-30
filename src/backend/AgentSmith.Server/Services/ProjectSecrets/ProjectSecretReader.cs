using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: the names a project stores, with who set each and when; null for a project with no config row.</summary>
internal sealed class ProjectSecretReader(IProjectConfigRows rows, ISecretVault vault, ProjectSpelling spelling)
{
    public async Task<ProjectSecretsView?> ReadAsync(string project, CancellationToken ct)
    {
        if (await rows.IdOfAsync(spelling.Of(project), ct) is not { } id) return null;
        var states = await vault.StatesAsync(SecretScope.Project(id), ct);
        return new ProjectSecretsView([.. states.OrderBy(s => s.Name, StringComparer.Ordinal)
            .Select(s => new ProjectSecretStateView(s.Name, s.SetBy, s.SetAt))]);
    }
}

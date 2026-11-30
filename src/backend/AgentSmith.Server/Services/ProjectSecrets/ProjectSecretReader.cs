using AgentSmith.Application.Services.Secrets;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: the names a project stores, with who set each and when; null for a project with no config row.
/// 2026-11-30-9f35b: and the project's references with their sources.</summary>
internal sealed class ProjectSecretReader(
    IProjectConfigRows rows, ISecretVault vault, ProjectSpelling spelling, ProjectSecretReferences references)
{
    public async Task<ProjectSecretsView?> ReadAsync(string project, CancellationToken ct)
    {
        var name = spelling.Of(project);
        if (await rows.IdOfAsync(name, ct) is not { } id) return null;
        var states = await vault.StatesAsync(SecretScope.Project(id), ct);
        return new ProjectSecretsView(
            [.. states.OrderBy(s => s.Name, StringComparer.Ordinal).Select(s => new ProjectSecretStateView(s.Name, s.SetBy, s.SetAt, s.Readable))],
            [.. references.Of(name).Select(ProjectSecretReferenceView.Of)]);
    }
}

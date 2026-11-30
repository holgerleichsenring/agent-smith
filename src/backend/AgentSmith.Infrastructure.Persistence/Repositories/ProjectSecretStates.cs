using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-11-30-9f35d: one name's state in a project's scope, through the vault in a scope of its own — the callers
/// (the answer inbox, the series beat) are singletons.</summary>
public sealed class ProjectSecretStates(IServiceScopeFactory scopes, IProjectConfigRows rows) : IProjectSecretStates
{
    public async Task<StoredSecretState?> StateAsync(string project, string name, CancellationToken ct)
    {
        if (await rows.IdOfAsync(project, ct) is not { } id) return null;
        using var scope = scopes.CreateScope();
        var states = await scope.ServiceProvider.GetRequiredService<ISecretVault>().StatesAsync(SecretScope.Project(id), ct);
        return states.FirstOrDefault(s => string.Equals(s.Name, name.ToUpperInvariant(), StringComparison.Ordinal));
    }
}

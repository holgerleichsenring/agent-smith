using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-12-02-765fb: IPocRemovalStore, a scope per operation over the scoped repository.</summary>
public sealed class DbPocRemovalStore(IServiceScopeFactory scopeFactory) : IPocRemovalStore
{
    public async Task RemoveAsync(long pocId, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PocRemovalRepository>().RemoveAsync(pocId, ct);
    }
}

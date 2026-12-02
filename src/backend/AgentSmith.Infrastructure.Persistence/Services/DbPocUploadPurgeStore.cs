using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-11-23-c81ee: IPocUploadPurgeStore, a scope per operation over the scoped repository.</summary>
public sealed class DbPocUploadPurgeStore(IServiceScopeFactory scopeFactory) : IPocUploadPurgeStore
{
    public async Task<int> PurgeUploadsAsync(DateTimeOffset olderThan, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PocUploadPurgeRepository>().PurgeUploadsAsync(olderThan, ct);
    }
}

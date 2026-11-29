using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-11-29-c7c2f: a series run's record removed — the row is the whole record; its tickets' runs are rows of their own and stay.</summary>
public sealed partial class SeriesRunRepository
{
    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Set<SeriesRun>()
            .Where(s => s.SeriesRunId == id).ExecuteDeleteAsync(cancellationToken) > 0;
    }
}

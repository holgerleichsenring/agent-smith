using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-11-30-9f35a: a project's config row by EntityType 'project' and its name, as project memories resolve it
/// (2026-11-10-fcd7a); a scope per question, because the callers are singletons.</summary>
public sealed class ProjectConfigRows(IServiceScopeFactory scopes) : IProjectConfigRows
{
    public async Task<long?> IdOfAsync(string project, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(project);
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Set<ConfigEntity>().AsNoTracking()
            .Where(e => e.EntityType == UnmovedTicketRepository.ProjectDocType && e.EntityId == project)
            .Select(e => (long?)e.Id).FirstOrDefaultAsync(ct);
    }
}

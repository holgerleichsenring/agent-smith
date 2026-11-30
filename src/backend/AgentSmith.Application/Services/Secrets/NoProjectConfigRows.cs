using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>2026-11-30-9f35a: without a relational store no project has a config row, so none holds secrets.</summary>
public sealed class NoProjectConfigRows : IProjectConfigRows
{
    public Task<long?> IdOfAsync(string project, CancellationToken ct) => Task.FromResult<long?>(null);
}

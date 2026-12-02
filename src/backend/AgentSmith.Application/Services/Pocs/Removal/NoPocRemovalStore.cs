using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Removal;

/// <summary>2026-12-02-765fb: without a database no PoC row exists, so nothing is removed.</summary>
public sealed class NoPocRemovalStore : IPocRemovalStore
{
    public Task RemoveAsync(long pocId, CancellationToken ct) => Task.CompletedTask;
}

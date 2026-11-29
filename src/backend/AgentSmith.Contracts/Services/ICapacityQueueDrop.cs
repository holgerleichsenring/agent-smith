using AgentSmith.Contracts.Models;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-11-29-c7c2f: the capacity-queue pump's own drop — finalize the entry's reserved run, remove the entry, announce
/// the end — reached by a repair through this contract, so a dropped entry ends the way the pump ends one.
/// </summary>
public interface ICapacityQueueDrop
{
    Task DropAsync(CapacityQueueEntry head, string reason, CancellationToken ct, string? endKind = null);
}

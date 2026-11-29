using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Admin.Repairs;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Repairs;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Admin.Config;

namespace AgentSmith.Server.Services.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: the diff a set of configuration changes would make — each item, read as a draft reads it
/// (<see cref="ConfigChangeItemReader"/>), with what the store holds now and what it would hold — and the digest of that
/// state. The confirmed call hands the config run the items with their current state as Before, so the run refuses any
/// item that changed after this read.
/// </summary>
public sealed class ConfigChangePreview(IConfigStore store, ConfigEntityKinds kinds, OrphanedSecretValues orphans)
{
    internal const string Kind = "config-change";

    /// <summary>The items with their current state, the diff lines and the digest.</summary>
    public async Task<(IReadOnlyList<ConfigChangeItem> Items, RepairPreview Preview)> ReadAsync(
        IReadOnlyList<ConfigChangeItem> changes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var items = new List<ConfigChangeItem>();
        var reader = new ConfigChangeItemReader(store, kinds, orphans);
        foreach (var change in changes)
            items.Add(await reader.ReadAsync(change.Operation, change.Kind, change.Id, change.Document, ct));
        var lines = items.Select(i => $"{i.Operation} {i.Kind}/{i.Id}: {i.Before ?? "(none)"} -> {(i.Operation == ConfigChangeItem.Delete ? "(deleted)" : i.Document ?? "{}")}").ToList();
        return (items, new RepairPreview(Kind, lines, RepairDigest.Of(Kind, new RepairTarget(), lines)));
    }

    /// <summary>Whether an item touches a secret — a secret entity or a stored secret value — which needs secrets.write too.</summary>
    public static bool TouchesSecrets(IEnumerable<ConfigChangeItem> changes) =>
        changes.Any(c => OrphanedSecretValues.Is(c.Kind) || string.Equals(c.Kind, "secrets", StringComparison.OrdinalIgnoreCase));
}

using System.Text.Json;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Exceptions;

namespace AgentSmith.Server.Services.Admin.Config;

/// <summary>
/// 2026-11-29-c7c2f: one configuration change as a draft holds it — upsert or delete, an upsert's document parsed, a
/// stored secret value only ever deleted — with what the store holds now as its Before. The admin assistant's draft and
/// the config-change route read items through it, so both take the same changes. Moved out of AdminConfigDraftTools.
/// </summary>
public sealed class ConfigChangeItemReader(IConfigStore store, ConfigEntityKinds kinds, OrphanedSecretValues orphans)
{
    /// <summary>The item with its current state; throws <see cref="ConfigurationException"/> or <see cref="JsonException"/>
    /// for a change no draft may hold.</summary>
    public async Task<ConfigChangeItem> ReadAsync(string operation, string kind, string id, string? document, CancellationToken ct)
    {
        if (OrphanedSecretValues.Is(kind))
            return new ConfigChangeItem(operation, OrphanedSecretValues.Kind, id, null, await orphans.DraftAsync(store, operation, id, ct));
        var before = kinds.Read(store, kind, id);
        if (operation == ConfigChangeItem.Delete) return new ConfigChangeItem(operation, kind, id, null, before);
        if (operation != ConfigChangeItem.Upsert) throw new ConfigurationException($"operation is 'upsert' or 'delete', not '{operation}'.");
        using var parsed = JsonDocument.Parse(document ?? throw new ConfigurationException("an upsert carries the entity's document."));
        return new ConfigChangeItem(operation, kind, id, parsed.RootElement.GetRawText(), before);
    }
}

using System.ComponentModel;
using System.Text.Json;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Admin.Config;

/// <summary>
/// 2026-11-17-f3a8c: the admin assistant's configuration draft — read an entity as the store holds it, draft its
/// full new document or its removal, drop a drafted change. Nothing is written here: the draft is shown with an Apply
/// button, and Apply runs a config run.
/// </summary>
public sealed class AdminConfigDraftTools(
    IConfigStore store, ConfigEntityKinds kinds, OrphanedSecretValues orphans, AdminConfigDraft draft, ILogger logger)
{
    [Description("Reads one configuration entity as the Config studio holds it (null when absent). kind is one of: "
        + "agents, trackers, repos, projects, mcp-servers, secrets, connections, design-sources, settings/<type>, or "
        + "secret-values (a stored value whose catalog secret is gone: its name and when it was set, never the value); "
        + "for settings the id is ignored.")]
    public async Task<string> ReadConfigEntity(string kind, string id, CancellationToken cancellationToken = default)
    {
        try
        {
            return (OrphanedSecretValues.Is(kind) ? await orphans.ReadAsync(store, id, cancellationToken) : kinds.Read(store, kind, id)) ?? "null";
        }
        catch (ConfigurationException ex)
        {
            logger.LogDebug(ex, "The admin assistant read an unknown configuration kind {Kind}", kind);
            return ex.Message;
        }
    }

    [Description("Drafts a configuration change for the administrator to apply: operation 'upsert' with the entity's "
        + "full JSON document (as read_config_entity shows it; to duplicate, read one and draft it under the new id), or "
        + "'delete'. An orphaned stored secret value (kind secret-values, listed by read_secrets) can only be deleted. "
        + "Drafting the same kind and id again replaces that change. Returns the draft so far.")]
    public async Task<string> DraftConfigChange(
        string operation, string kind, string id, string? document = null, CancellationToken cancellationToken = default)
    {
        try
        {
            draft.Put(await new ConfigChangeItemReader(store, kinds, orphans).ReadAsync(operation, kind, id, document, cancellationToken));
            return Summary();
        }
        catch (Exception ex) when (ex is ConfigurationException or JsonException)
        {
            logger.LogDebug(ex, "The admin assistant's draft of {Kind}/{Id} was not taken", kind, id);
            return $"Not drafted: {ex.Message}";
        }
    }

    [Description("Removes the drafted change of one entity from the draft. Returns the draft so far.")]
    public string DropConfigChange(string kind, string id) =>
        draft.Drop(kind, id) ? Summary() : $"No change of {kind}/{id} is drafted. {Summary()}";

    private string Summary() => draft.Items.Count == 0
        ? "The draft is empty."
        : "Drafted: " + string.Join("; ", draft.Items.Select(i => $"{i.Operation} {i.Kind}/{i.Id}"));
}

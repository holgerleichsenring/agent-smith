using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Tickets;
using AgentSmith.Infrastructure.Core.Services.Configuration;

namespace AgentSmith.Infrastructure.Migration.Services.ConfigDocuments;

/// <summary>2026-11-30-de1ed: the edits <see cref="NamePinMigration"/> makes to one stored tracker document.</summary>
internal static class TrackerNamePin
{
    private const string LabelNamesField = nameof(RawTrackerEntry.LabelNames);
    private const string AssigneeField = nameof(RawTrackerEntry.AssigneeName);

    /// <summary>Each state the tracker leaves unnamed — no key, or a blank name the vocabulary skips — gets its old
    /// word; false when every state is named.</summary>
    public static bool Labels(JsonObject doc, RawTrackerEntry entry)
    {
        var missing = Enum.GetValues<TicketLifecycleStatus>().Except(Named(entry)).ToList();
        if (missing.Count == 0) return false;
        var key = PropertyName(doc, LabelNamesField);
        if (doc[key] is not JsonObject names)
        {
            names = [];
            doc[key] = names;
        }
        foreach (var status in missing)
        {
            var word = LifecycleLabels.For(status)[LifecycleLabels.Prefix.Length..];
            // A blank name under another spelling of the key ('in_progress') gives way to the canonical one.
            foreach (var blank in names.Where(p => Parses(p.Key, status)).Select(p => p.Key).ToList()) names.Remove(blank);
            names[word] = LifecycleLabels.RetiredPrefix + word;
        }
        return true;
    }

    private static IEnumerable<TicketLifecycleStatus> Named(RawTrackerEntry entry) =>
        (entry.LabelNames ?? []).Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
            .Select(kv => LifecycleLabels.TryParseName(kv.Key, out var status) ? status : (TicketLifecycleStatus?)null)
            .OfType<TicketLifecycleStatus>();

    private static bool Parses(string key, TicketLifecycleStatus status) =>
        LifecycleLabels.TryParseName(key, out var parsed) && parsed == status;

    /// <summary>An unset assignee gets <paramref name="retired"/>; false when one is set.</summary>
    public static bool Assignee(JsonObject doc, RawTrackerEntry entry, string retired)
    {
        if (!string.IsNullOrWhiteSpace(entry.AssigneeName)) return false;
        doc[PropertyName(doc, AssigneeField)] = retired;
        return true;
    }

    // The document's own spelling of a property (the store binds case-insensitively), or the serializer's.
    private static string PropertyName(JsonObject doc, string name) =>
        doc.Select(p => p.Key).FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase)) ?? name;
}

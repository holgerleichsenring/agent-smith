using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Services;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Migration.Services.ConfigDocuments;

/// <summary>
/// 2026-11-30-de1ed: every tracker stored before the rename keeps the words its board shows, ONCE — its
/// <c>label_names</c> gains <c>agent-smith:&lt;state&gt;</c> for each lifecycle state it leaves unnamed, and a Jira
/// tracker with no <c>assignee_name</c> gains <c>Agent Smith</c>. The code defaults then move to the codeably words,
/// which only a tracker created afterwards gets. The pin is ordinary configuration the studio shows and edits. A
/// document it does not change is not re-saved (a save bumps its version). A failure is logged and left unrecorded,
/// so the next migrate tries again.
/// </summary>
public sealed class NamePinMigration(
    ConfigDocumentAssembler assembler, ILogger<NamePinMigration> logger) : IDataMigration
{
    /// <summary>The assignee a Jira trigger matched before 2026-11-30-de1ed moved the default.</summary>
    public const string RetiredAssigneeName = "Agent Smith";

    private const string Actor = "name-pin-migration";
    private const string Note = "the board's agent-smith words pinned before the codeably defaults (2026-11-30-de1ed)";
    private static readonly JsonSerializerOptions Json = new ConfigDocJson().Options;

    public string Id => "2026-11-30-de1ed-name-pins";

    public string? ShippedWith => null;

    /// <summary>A new installation's trackers are created after the rename and get the codeably words.</summary>
    public bool ProvenOnCreatedStore => true;

    public Task<bool> RunAsync(AgentSmithDbContext db, CancellationToken ct) =>
        Task.FromResult(TryRewrite(new ContextConfigDocumentStore(db)));

    /// <summary>Rewrite that logs a failure instead of throwing; false when it did not complete.</summary>
    public bool TryRewrite(IConfigDocumentStore documents)
    {
        try
        {
            Rewrite(documents);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The stored trackers could not be pinned to their agent-smith words");
            return false;
        }
    }

    /// <summary>How many tracker documents were pinned. Zero is the steady state.</summary>
    public int Rewrite(IConfigDocumentStore documents)
    {
        ArgumentNullException.ThrowIfNull(documents);
        var rows = documents.LoadAll();
        var foldedAssignee = FoldedAssigneeTrackers(rows);
        var rewritten = 0;
        foreach (var row in rows.Where(r => r.Type == ConfigDocTypes.Tracker))
        {
            if (JsonNode.Parse(row.Doc) is not JsonObject doc
                || JsonSerializer.Deserialize<RawTrackerEntry>(row.Doc, Json) is not { } entry) continue;
            var assignee = entry.Type == TrackerType.Jira && !foldedAssignee.Contains(row.Id)
                && TrackerNamePin.Assignee(doc, entry, RetiredAssigneeName);
            if (!(TrackerNamePin.Labels(doc, entry) | assignee)) continue;
            var json = doc.ToJsonString();
            documents.Save(new ConfigDocWrite(row.Type, row.Id, json, row.Version, assembler.EdgesFor(row.Type, json), Actor, Note));
            logger.LogInformation("Pinned the agent-smith words on tracker {Id}", row.Id);
            rewritten++;
        }
        return rewritten;
    }

    // A project still carrying a legacy jira_trigger block with an assignee hands it to its tracker on every load
    // (LegacyTriggerTrackerFill fills an unset field only), so a pin there would replace the assignee it matched.
    private static HashSet<string> FoldedAssigneeTrackers(IEnumerable<ConfigDocRow> rows) =>
        rows.Where(r => r.Type == ConfigDocTypes.Project)
            .Select(r => JsonSerializer.Deserialize<RawProjectEntry>(r.Doc, Json))
            .Where(p => p is not null && !string.IsNullOrWhiteSpace(p.LegacyJiraTrigger?.AssigneeName))
            .Select(p => p!.Tracker)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}

using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Services;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Migration.Services.ConfigDocuments;

/// <summary>
/// 2026-11-30-de1eb: a project's stored <c>coding_principles_path</c> — on the project or on one of its pipelines —
/// that points into the retired methodology directory is rewritten to the current one, ONCE, because nothing reads the
/// retired directory any more and re-running init moves the file there. A document naming no such path is not re-saved
/// (a save bumps its version). A failure is logged and left unrecorded, so the next migrate tries again.
/// </summary>
public sealed class PrinciplesPathMigration(
    ConfigDocumentAssembler assembler, ILogger<PrinciplesPathMigration> logger) : IDataMigration
{
    private const string Actor = "principles-path-migration";
    private const string Note = "coding_principles_path moved from " + ProjectMetaPaths.RetiredRoot + "/ to "
        + ProjectMetaPaths.Root + "/ (2026-11-30-de1eb)";
    private const string Field = "CodingPrinciplesPath";
    private const string RetiredPrefix = ProjectMetaPaths.RetiredRoot + "/";

    public string Id => "2026-11-30-de1eb-principles-path";

    public string? ShippedWith => null;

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
            logger.LogError(ex, "The stored coding_principles_path values could not be moved to {Root}/", ProjectMetaPaths.Root);
            return false;
        }
    }

    /// <summary>How many project documents were rewritten. Zero is the steady state.</summary>
    public int Rewrite(IConfigDocumentStore documents)
    {
        ArgumentNullException.ThrowIfNull(documents);
        var rewritten = 0;
        foreach (var row in documents.LoadAll().Where(r => r.Type == ConfigDocTypes.Project))
        {
            if (JsonNode.Parse(row.Doc) is not { } doc || !Move(doc)) continue;
            var json = doc.ToJsonString();
            documents.Save(new ConfigDocWrite(row.Type, row.Id, json, row.Version, assembler.EdgesFor(row.Type, json), Actor, Note));
            logger.LogInformation("Moved coding_principles_path to {Root}/ in project {Id}", ProjectMetaPaths.Root, row.Id);
            rewritten++;
        }
        return rewritten;
    }

    // The project's own field and each pipeline's: every object of the document, whatever its depth.
    private static bool Move(JsonNode node) => node switch
    {
        JsonObject obj => obj.ToList().Aggregate(false, (moved, p) => MoveProperty(obj, p.Key, p.Value) | moved),
        JsonArray array => array.Where(n => n is not null).Aggregate(false, (moved, n) => Move(n!) | moved),
        _ => false,
    };

    private static bool MoveProperty(JsonObject owner, string key, JsonNode? value)
    {
        if (value is null) return false;
        if (!string.Equals(key, Field, StringComparison.OrdinalIgnoreCase)) return Move(value);
        if (value.GetValueKind() != System.Text.Json.JsonValueKind.String) return false;
        var path = value.GetValue<string>();
        if (!path.StartsWith(RetiredPrefix, StringComparison.Ordinal)) return false;
        owner[key] = ProjectMetaPaths.Root + "/" + path[RetiredPrefix.Length..];
        return true;
    }
}

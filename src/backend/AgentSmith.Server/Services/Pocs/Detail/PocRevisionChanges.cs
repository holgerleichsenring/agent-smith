using AgentSmith.Application.Services.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Pocs.Detail;

/// <summary>
/// 2026-12-02-29a3b: what a revision changed, for the Deployments table — the files added, removed or with another sha256
/// than in the next older revision that has a manifest. Each manifest is read once and compared with that one only. A
/// revision without a manifest (refused, or not validated yet) changed nothing anyone can name: null. The first one with
/// a manifest is the first import.
/// </summary>
internal static class PocRevisionChanges
{
    public readonly record struct Change(int? ChangedFiles, bool FirstImport);

    /// <summary>The change of every revision, by its number.</summary>
    public static IReadOnlyDictionary<int, Change> Of(IEnumerable<PocRevision> revisions)
    {
        ArgumentNullException.ThrowIfNull(revisions);
        var changes = new Dictionary<int, Change>();
        IReadOnlyDictionary<string, PocManifestEntry>? older = null;
        foreach (var revision in revisions.OrderBy(r => r.Number))
        {
            if (revision.ManifestJson is not { } json)
            {
                changes[revision.Number] = new Change(null, false);
                continue;
            }
            var files = PocManifest.FromJson(json).Files;
            changes[revision.Number] = older is null ? new Change(null, true) : new Change(Count(older, files), false);
            older = files;
        }
        return changes;
    }

    private static int Count(IReadOnlyDictionary<string, PocManifestEntry> older, IReadOnlyDictionary<string, PocManifestEntry> newer) =>
        newer.Count(file => !older.TryGetValue(file.Key, out var was) || was.Sha256 != file.Value.Sha256)
        + older.Keys.Count(path => !newer.ContainsKey(path));
}

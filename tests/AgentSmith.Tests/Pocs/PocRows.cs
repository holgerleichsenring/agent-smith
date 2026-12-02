using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-11-23-933da: PoC rows as the later slices' admission writes them. 2026-11-23-c81ed: a ready row carries
/// the desired state a deploy recorded (revision 1 with <see cref="Digest"/>), as a real ready PoC does — a ready row
/// without one is a pending delete. 2026-12-02-765fb: <c>withoutAddress</c> is an undeployed row migrated from the old deleted
/// state that lost its address (LiveName null).</summary>
internal static class PocRows
{
    public const string Digest = "sha256:1111111111111111111111111111111111111111111111111111111111111111";

    public static Poc Poc(string name, string project, string target = "main", bool withoutAddress = false)
    {
        return new Poc
        {
            Name = name, Title = name, Address = name, LiveName = withoutAddress ? null : name, Project = project, Target = target, // b518d
            Folder = $"pocs/{name}", Branch = PocBranch.Of(target, name), Owner = OwnerOf(project), OwnerName = project,
            State = withoutAddress ? PocStates.Undeployed : PocStates.Ready,
            Revision = withoutAddress ? null : 1, ImageDigest = withoutAddress ? null : Digest,
        };
    }

    /// <summary>2026-12-01-9351b: who is let in is decided on the row, so a poc-&lt;group&gt; row is owned by the fixtures' caller of
    /// that group, '&lt;group&gt;-person' (PocsAuthorityFixture); any other project by '&lt;project&gt;-sub'.</summary>
    public static string OwnerOf(string project) =>
        project.StartsWith("poc-", StringComparison.Ordinal) ? $"{project[4..]}-person" : $"{project}-sub";

    public static PocAuditEntry Entry(long pocId, string act, string? runId, long at = 1) =>
        new() { PocId = pocId, AtTicks = at, Actor = "ann", Act = act, RunId = runId };

    public static async Task<Poc> AddAsync(AgentSmithDbContext db, Poc poc)
    {
        db.Add(poc);
        await db.SaveChangesAsync();
        return poc;
    }
}

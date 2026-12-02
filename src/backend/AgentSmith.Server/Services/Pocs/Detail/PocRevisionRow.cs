namespace AgentSmith.Server.Services.Pocs.Detail;

/// <summary>2026-11-23-c81ed: one revision on a PoC's detail page — its state, pushed digest, how its latest rollout ended,
/// the run that took it in, its source commit, whether the caller may roll back to it, and whether the row runs it.
/// 2026-12-01-7cfbc: when it was uploaded and the stage it is blocked at, for the PoC's story.</summary>
internal sealed record PocRevisionRow(
    int Number, string State, string? Digest, string? RolloutState, DateTimeOffset? RolloutAt, string? RunId, string? CommitSha,
    bool MayRollBack, bool Current, DateTimeOffset UploadedAt, string? BlockedStage)
{
    /// <summary>2026-12-02-d5ff: the address that answered after a follow without Argo CD, null when none did.</summary>
    public string? LiveUrl { get; init; }

    /// <summary>2026-12-02-765fe: its code scan and image scan, for the History marks and the Running line.</summary>
    public Revisions.PocScanFacts? Scans { get; init; }

    /// <summary>2026-12-02-29a3b: who imported it — the owner's or a co-maker's name, else the principal as stored.</summary>
    public string? By { get; init; }

    /// <summary>2026-12-02-29a3b: the files it changed against the next older revision with a manifest (PocRevisionChanges).</summary>
    public int? ChangedFiles { get; init; }

    /// <summary>2026-12-02-29a3b: the first revision with a manifest.</summary>
    public bool FirstImport { get; init; }
}

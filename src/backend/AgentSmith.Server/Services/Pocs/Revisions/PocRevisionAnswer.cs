using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>2026-11-23-933dc: GET /api/pocs/{pocId}/revisions/{n} — the revision, its verdict (masked snippets only), the
/// agent's explanation (untrusted text), and whether the caller may overrule it, or why not.</summary>
internal sealed record PocRevisionAnswer(
    long PocId, string Name, int Revision, int LatestRevision, string State, string? RunId, string? CommitSha,
    PocScanVerdict? Verdict, string? Explanation, bool MayOverrule, string? WhyNot)
{
    /// <summary>2026-11-23-933dd: the stage a blocked revision is blocked at ('code' | 'image').</summary>
    public string? BlockedStage { get; init; }

    /// <summary>2026-11-23-933dd: the image scan's verdict — its blocks, or the notes of a pushed image.</summary>
    public PocScanVerdict? ImageVerdict { get; init; }

    public string? Digest { get; init; }

    /// <summary>2026-11-23-933dd: the host pipeline run that built (or is building) the revision.</summary>
    public string? PipelineUrl { get; init; }

    /// <summary>2026-12-01-7cfbc: when it was uploaded, how its latest rollout follow ended and when, and the PoC's run still
    /// under way (the page re-reads while it is set).</summary>
    public DateTimeOffset? UploadedAt { get; init; }

    public string? RolloutState { get; init; }

    public DateTimeOffset? RolloutAt { get; init; }

    public string? LiveRunId { get; init; }

    /// <summary>2026-12-01-b518d: what people call the PoC (Name is its technical key).</summary>
    public string? Title { get; init; }

    /// <summary>2026-12-02-765fe: its code scan and its image scan, told apart.</summary>
    public PocScanFacts? Scans { get; init; }

    /// <summary>2026-12-02-29a3b: the PoC's audit entries recorded with this revision, oldest first.</summary>
    public IReadOnlyList<Detail.PocAuditView> Audit { get; init; } = [];

    /// <summary>2026-12-02-d593: the PoC runs this revision.</summary>
    public bool Current { get; init; }

    /// <summary>2026-12-02-d593: the address that answered the check after a follow without Argo CD (2026-12-02-d5ff).</summary>
    public string? LiveUrl { get; init; }

    /// <summary>2026-12-02-d593: the PoC's link while it is ready (PocAddress), on the revision it runs only, so the
    /// stepper's Live stage links it.</summary>
    public string? Url { get; init; }
}

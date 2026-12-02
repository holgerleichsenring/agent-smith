namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-11-23-933db: one uploaded archive of a PoC, numbered per PoC. The import writes it admitted, naming where the
/// archive is stored (the ReferenceFile byte store under <see cref="UploadSession"/> and set <see cref="UploadId"/>);
/// the poc-deploy run's intake records it validated (with its manifest, port, entrypoint and base image) or refused
/// (with the reason), once; 2026-11-23-933dc: the code scan records it blocked or overruled with its verdict, and the
/// commit its sha. A retried Start of the same upload finds its revision by <see cref="UploadId"/>.
/// </summary>
public sealed class PocRevision : EntityBase
{
    public long Id { get; set; }

    public long PocId { get; set; }

    /// <summary>1 for a PoC's first upload, the latest + 1 after it.</summary>
    public int Number { get; set; }

    /// <summary>The owner-keyed session key 'poc-upload:&lt;16 hex&gt;' the archive is stored under.</summary>
    public string UploadSession { get; set; } = string.Empty;

    /// <summary>The set id the byte store minted for the archive.</summary>
    public string UploadId { get; set; } = string.Empty;

    /// <summary>One of PocRevisionStates.</summary>
    public string State { get; set; } = string.Empty;

    /// <summary>The principal who imported it.</summary>
    public string Actor { get; set; } = string.Empty;

    /// <summary>The poc-deploy run that took it in; null until the run's claim.</summary>
    public string? RunId { get; set; }

    /// <summary>Path (after the ignore list and the top-folder strip) -> sha256, crc32, size; set once validated.</summary>
    public string? ManifestJson { get; set; }

    public int? Port { get; set; }

    public string? Entrypoint { get; set; }

    public string? BaseImage { get; set; }

    /// <summary>Why the intake refused it.</summary>
    public string? Reason { get; set; }

    /// <summary>2026-11-23-933dc: the code scan's verdict (PocScanVerdict JSON: blocks and notes, masked snippets only).</summary>
    public string? VerdictJson { get; set; }

    /// <summary>2026-11-23-933dc: the agent's explanation of a blocked verdict — untrusted text no rule reads.</summary>
    public string? Explanation { get; set; }

    /// <summary>2026-11-23-933dc: the finding ids overrules lifted, keyed by stage ({"code": [...], "image": [...]}).</summary>
    public string? OverruledIdsJson { get; set; }

    /// <summary>2026-11-23-933dc: the source-repo commit holding the revision's files.</summary>
    public string? CommitSha { get; set; }

    /// <summary>2026-11-23-933dd: the pushed image's digest ('sha256:…') the registry confirmed.</summary>
    public string? Digest { get; set; }

    /// <summary>2026-11-23-933dd: the host pipeline run building it, stored before its first read.</summary>
    public string? PipelineRunId { get; set; }

    public string? PipelineUrl { get; set; }

    /// <summary>2026-11-23-933dd: the image scan's verdict (PocScanVerdict JSON); <see cref="VerdictJson"/> stays the code scan's.</summary>
    public string? ImageVerdictJson { get; set; }

    /// <summary>2026-11-23-933dd: the stage a blocked revision is blocked at ('code' | 'image'), null when not blocked.</summary>
    public string? BlockedStage { get; set; }

    /// <summary>2026-12-02-765fe: when the code scan's verdict was recorded (UTC ticks) and how long that scan took (ms);
    /// null for a revision scanned before.</summary>
    public long? CodeScannedAtTicks { get; set; }

    public int? CodeScanMs { get; set; }

    /// <summary>2026-12-02-765fe: when the image scan's result was recorded (UTC ticks) — it runs inside the host pipeline,
    /// so its time is the pipeline's; null for a revision built before.</summary>
    public long? ImageScannedAtTicks { get; set; }

    /// <summary>2026-11-23-c81ec: how the latest rollout follow of this revision ended (PocRolloutStates: healthy |
    /// failed; 2026-12-02-d5ff: unfollowed | refused), null while none ended.</summary>
    public string? RolloutState { get; set; }

    /// <summary>2026-11-23-c81ec: when that follow ended, UTC ticks.</summary>
    public long? RolloutAtTicks { get; set; }

    /// <summary>2026-11-23-c81ec: the GitOps commit the latest follow of this revision followed — the Rollout page's link.</summary>
    public string? RolloutCommitSha { get; set; }

    /// <summary>2026-12-02-d5ff: after a follow without Argo CD, the address that answered the check (scheme://host) —
    /// the PoC's link from then on; null when none answered or nothing was checked.</summary>
    public string? LiveUrl { get; set; }
}

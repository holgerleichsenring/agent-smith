namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-11-23-933da: one PoC — an uploaded app hosted on a target. It belongs to its owner's poc- project, so who may
/// see it was answered by that project's visibility; 2026-12-01-9351b: it is answered by its owner and co-makers (<see cref="Makers"/>). The desired state (<see cref="Replicas"/>, <see cref="Revision"/>,
/// <see cref="ImageDigest"/>) is read by every render and changed only by the lifecycle acts. Times are UTC ticks.
/// </summary>
public sealed class Poc : EntityBase, IProjectOwned
{
    public long Id { get; set; }

    /// <summary>2026-12-01-b518d: the TECHNICAL KEY, fixed at creation — '&lt;id&gt;-&lt;slug of the title&gt;' for a new PoC, its
    /// old name for one created before (so its resources never move). It names the branch, the namespace poc-&lt;key&gt; (and
    /// the Argo CD Application), the GitOps file, the image repository and {app} in templates.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>2026-12-01-b518d: what people call the PoC — free text, set at import, editable; two PoCs may share it.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>2026-12-01-b518d: the subdomain the PoC is reached at — a DNS label put into the target's domain_pattern for
    /// {host}; unique per target among non-deleted PoCs through <see cref="LiveName"/>; editable.</summary>
    public string Address { get; set; } = string.Empty;

    /// <summary>The ADDRESS while the PoC is not deleted (2026-12-01-b518d; before, the name, which equalled it), null once
    /// deleted, so a deleted PoC frees its address. Only c81ed's settled delete clears it. The column keeps its old name.</summary>
    public string? LiveName { get; set; }

    /// <summary>The owner's poc- project.</summary>
    public string Project { get; set; } = string.Empty;

    public string Target { get; set; } = string.Empty;

    /// <summary>Copied at creation so a later settings edit never moves it: 2026-12-01-9351a '&lt;root&gt;/&lt;key&gt;' for a new PoC,
    /// '&lt;root&gt;/&lt;project&gt;/&lt;key&gt;' for one created before.</summary>
    public string Folder { get; set; } = string.Empty;

    /// <summary>2026-12-01-9351a: the source repo branch the PoC's code lives on (PocBranch), minted with <see cref="Folder"/> and
    /// never recomputed — 'poc/&lt;target&gt;/&lt;key&gt;' for a new PoC, its former 'poc/&lt;target&gt;/&lt;project&gt;/&lt;key&gt;' backfilled for
    /// one created before.</summary>
    public string Branch { get; set; } = string.Empty;

    /// <summary>The owner's principal (SpecDialogOwnership.PrincipalOf).</summary>
    public string Owner { get; set; } = string.Empty;

    public string OwnerName { get; set; } = string.Empty;

    /// <summary>One of PocStates.</summary>
    public string State { get; set; } = string.Empty;

    public int Replicas { get; set; } = 1;

    /// <summary>The revision the GitOps manifest names.</summary>
    public int? Revision { get; set; }

    /// <summary>'sha256:&lt;64 hex&gt;'.</summary>
    public string? ImageDigest { get; set; }

    /// <summary>2026-11-23-c81eb: the readiness probe's HTTP path; null probes the port over TCP. Part of the desired
    /// state, written with it by the GitOps commit; set by the owner on the detail page (c81ed).</summary>
    public string? ReadinessPath { get; set; }

    /// <summary>Written only by c81ee's extend run; null means created + the target's lifetime_days.</summary>
    public long? ExpiresAtTicks { get; set; }

    /// <summary>2026-11-23-c81ee: how many times the PoC was extended (the poc-extend run counts them).</summary>
    public int Extensions { get; set; }

    /// <summary>2026-11-23-c81ee: when its owner last saw a reminder on the detail page (UTC ticks); recorded only inside
    /// the reminder window, so a view after the expiry never counts.</summary>
    public long? ReminderSeenAtTicks { get; set; }

    public string? LastRunId { get; set; }

    /// <summary>2026-11-23-933dg: the plain variables, a JSON array of {name, value, set_by, set_at} ordered by name —
    /// committed in plain text as the PoC's ConfigMap, so they are not secret. Null holds none.</summary>
    public string? PlainVariablesJson { get; set; }

    /// <summary>2026-11-23-933dg: the seal fingerprint of the sealed files the GitOps branch holds; written only by
    /// 2026-11-23-c81eb's GitOps commit after the commit landed. A keyed digest: it reveals nothing of a value.</summary>
    public string? SealFingerprint { get; set; }

    /// <summary>2026-12-01-b518c: the set id of the picture its owner gave it — one ReferenceFile of kind 'image' under the
    /// session key 'poc-image:&lt;id&gt;'; null shows the built-in app icon. It is the picture's cache version too.</summary>
    public string? ImageSetId { get; set; }

    /// <summary>2026-12-01-9351b: the people working on it besides its owner; read with the row by PocRepository.</summary>
    public List<PocMaker> Makers { get; set; } = [];

    /// <summary>2026-12-01-9351b: whether this principal makes the PoC — its owner or one of its co-makers.</summary>
    public bool HasMaker(string principal) => Owner == principal || IsCoMaker(principal);

    /// <summary>2026-12-01-9351b: whether this principal is one of its co-makers (the owner is not).</summary>
    public bool IsCoMaker(string principal) => Makers.Any(m => m.Principal == principal);
}

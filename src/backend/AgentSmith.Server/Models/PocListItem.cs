namespace AgentSmith.Server.Models;

/// <summary>2026-11-23-933da: one PoC card — its host is made from its target's domain_pattern, null without one.</summary>
public sealed record PocListItem(
    long Id, string Name, string Project, string Target, string? Host, string State, string OwnerName, string? LastRunId,
    int? LatestRevision = null)
{
    /// <summary>2026-11-23-c81ee: its lifetime — the card's 'expires in N days' and 'expired' badge.</summary>
    public PocLifetimeView? Lifetime { get; init; }

    /// <summary>2026-12-01-7cfbc: https://host while the PoC is ready and has a host — the card's link.</summary>
    public string? Url { get; init; }

    /// <summary>2026-12-01-b518b: its last run, when that failed — the card's failure line.</summary>
    public PocLastFailureView? LastFailure { get; init; }

    /// <summary>2026-12-01-b518c: the version of its picture (GET /api/pocs/{id}/image), null for the built-in icon.</summary>
    public string? ImageVersion { get; init; }

    /// <summary>2026-12-01-b518d: what people call it (Name is its technical key) and the address its host is made from.</summary>
    public string Title { get; init; } = string.Empty;

    public string Address { get; init; } = string.Empty;

    /// <summary>2026-12-01-9351b: the caller works on it as a co-maker — the card's 'Shared with you'.</summary>
    public bool SharedWithYou { get; init; }
}

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-11-23-933db: what inserting a new Poc row came to.</summary>
public enum PocInsertOutcome
{
    Inserted,

    /// <summary>A non-deleted PoC on the target holds the address — a unique-index violation from a concurrent import
    /// included (2026-12-01-b518d: the address, which LiveName holds).</summary>
    AddressTaken,

    /// <summary>2026-12-01-b518d: an older non-deleted PoC on the target carries the minted key; the insert was rolled back.</summary>
    KeyTaken,

    /// <summary>The owner's live PoCs on the target would pass the per-person limit; the insert was rolled back.</summary>
    OverLimit,
}

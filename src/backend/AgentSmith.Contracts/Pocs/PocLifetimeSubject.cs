namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-11-23-c81ee: a live PoC as the lifetime pass and the expiry re-check read it — its state and desired state, its
/// lifetime facts and its last run (2026-12-02-765fc: the expiry-stop clock and the removal of a purged upload are gone).
/// </summary>
public sealed record PocLifetimeSubject(
    long PocId, string Name, string Target, string State, int Replicas, int? Revision, PocLifetimeFacts Lifetime,
    string? LastRunId);

namespace AgentSmith.Contracts.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: what a repair would change, line by line, and the digest of the state that was computed from. The
/// same call carrying the digest acts; once the state moves the digest no longer matches and nothing is acted on.
/// </summary>
public sealed record RepairPreview(string Kind, IReadOnlyList<string> Changes, string Digest);

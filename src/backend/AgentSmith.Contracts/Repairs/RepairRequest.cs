namespace AgentSmith.Contracts.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: one repair a person asked for — the kind, the target, why, who, and the digest of the preview they
/// confirmed. The step recomputes the digest and acts only on a match.
/// </summary>
public sealed record RepairRequest(string Kind, RepairTarget Target, string Reason, string Person, string Digest);

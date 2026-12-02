namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>2026-12-02-765fe: one scan stage of a revision as its page shows it — its status (PocScanStatuses), when its
/// result was recorded and, for the code scan, how many seconds it took (null when unknown), its blocking findings, its
/// notes and how many findings an overrule lifted.</summary>
internal sealed record PocScanFact(string Status, DateTimeOffset? At, int? Seconds, int Blocks, int Notes, int Lifted);

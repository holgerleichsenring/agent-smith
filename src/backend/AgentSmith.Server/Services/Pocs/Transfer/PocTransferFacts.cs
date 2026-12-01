using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: what the brief of a transfer says — the PoC (title, key, address, owner), where its code
/// went (the mark), the revision's code and image scan verdicts, what became of the conversation's set, and the admin's
/// note.</summary>
internal sealed record PocTransferFacts(
    string Title, string Key, string? Url, string OwnerName, PocTransferMark Mark, PocScanVerdict? CodeScan, PocScanVerdict? ImageScan,
    string SetLine, string? Note);

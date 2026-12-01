using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: what a poc-transfer step tells the route that started it — where the code went (the mark),
/// the destination branch's head after the copy, and the folder as read back for the conversation.</summary>
public sealed record PocTransferReport(PocTransferMark Mark, string BranchHead, PocTransferRead Read);

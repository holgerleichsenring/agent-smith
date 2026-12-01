using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: the transferred folder as read back — its text files, the paths left out (binary or
/// unreadable), and why nothing was read when the folder is larger than a set.</summary>
public sealed record PocTransferRead(IReadOnlyList<ReferenceSetFile> Files, IReadOnlyList<string> LeftOut, string? NotRead);

using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: where a transfer copies from — the PoC target's source repo, the commit a revision was
/// committed as, and the PoC's folder in it.</summary>
public sealed record PocTransferSource(RepoConnection Repo, string CommitSha, string Folder);

using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: a transfer's source (repo, commit, folder) and the project repo it copies into.</summary>
public sealed record PocTransferPlace(PocTransferSource Source, RepoConnection Target);

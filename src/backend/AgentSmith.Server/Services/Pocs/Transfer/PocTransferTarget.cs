namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: a project a PoC can be handed to, with the names of its repos.</summary>
internal sealed record PocTransferTarget(string Project, IReadOnlyList<string> Repos);

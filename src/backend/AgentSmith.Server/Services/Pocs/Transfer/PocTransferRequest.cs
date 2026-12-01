namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: POST /api/pocs/{pocId}/transfer — the project the PoC goes to, its repo (needed when the
/// project has several) and the admin's note, appended to the conversation's brief.</summary>
internal sealed record PocTransferRequest(string? Project = null, string? Repo = null, string? Note = null);

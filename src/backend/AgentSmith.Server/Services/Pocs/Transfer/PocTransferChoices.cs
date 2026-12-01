namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: GET /api/pocs/{pocId}/transfer — where the code of this PoC lands in any project's repo
/// (branch and folder) and the projects the caller may hand it to.</summary>
internal sealed record PocTransferChoices(string Branch, string Folder, IReadOnlyList<PocTransferTarget> Projects);

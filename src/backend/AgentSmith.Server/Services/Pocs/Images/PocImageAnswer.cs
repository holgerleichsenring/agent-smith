namespace AgentSmith.Server.Services.Pocs.Images;

/// <summary>2026-12-01-b518c: PUT /api/pocs/{pocId}/image — the picture's new version, which the card and the detail page
/// read it by.</summary>
internal sealed record PocImageAnswer(string ImageVersion);

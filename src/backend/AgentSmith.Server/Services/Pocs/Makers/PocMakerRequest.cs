namespace AgentSmith.Server.Services.Pocs.Makers;

/// <summary>2026-12-01-9351b: POST /api/pocs/{id}/makers and PUT /api/pocs/{id}/owner — the subject of a person from the
/// candidates list.</summary>
internal sealed record PocMakerRequest(string? Subject);

namespace AgentSmith.Server.Services.Pocs.Naming;

/// <summary>2026-12-01-b518d: what a title or an address edit posts.</summary>
internal sealed record PocNamingRequest(string? Title, string? Address);

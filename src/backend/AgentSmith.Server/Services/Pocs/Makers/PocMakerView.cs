namespace AgentSmith.Server.Services.Pocs.Makers;

/// <summary>2026-12-01-9351b: one co-maker of a PoC — the id that removes them, their name, and whether it is the caller.</summary>
internal sealed record PocMakerView(long Id, string Name, bool IsYou);

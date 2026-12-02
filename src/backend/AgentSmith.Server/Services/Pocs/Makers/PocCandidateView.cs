namespace AgentSmith.Server.Services.Pocs.Makers;

/// <summary>2026-12-01-9351b: a person the PoC can be shared with or handed to — their subject (what the add and owner routes
/// take), their name, and whether they already work on it as a co-maker (then only an owner change applies).</summary>
internal sealed record PocCandidateView(string Subject, string Name, bool IsCoMaker);

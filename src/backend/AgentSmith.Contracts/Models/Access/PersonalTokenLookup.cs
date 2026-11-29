namespace AgentSmith.Contracts.Models.Access;

/// <summary>2026-11-29-6a82: a presented token's verdict and, unless the id is unknown, its row.</summary>
public sealed record PersonalTokenLookup(PersonalTokenVerdict Verdict, PersonalTokenRecord? Record);

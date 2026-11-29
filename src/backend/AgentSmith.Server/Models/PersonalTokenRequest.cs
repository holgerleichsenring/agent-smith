namespace AgentSmith.Server.Models;

/// <summary>2026-11-29-6a82: what a person asks for — a label, a scope (read, act or admin) and a lifetime in days.</summary>
public sealed record PersonalTokenRequest(string? Label, string? Scope, int Days);

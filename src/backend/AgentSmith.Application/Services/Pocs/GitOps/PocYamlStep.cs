namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-01-6f93: one step down a manifest — a mapping key, or (with <see cref="Key"/> null) a sequence
/// index.</summary>
public sealed record PocYamlStep(string? Key, int Index);

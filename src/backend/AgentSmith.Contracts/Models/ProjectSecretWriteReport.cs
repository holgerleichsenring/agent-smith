namespace AgentSmith.Contracts.Models;

/// <summary>2026-11-30-9f35a: how a project-secrets run ended — its run id and its line, which names names and operations,
/// never a value.</summary>
public sealed record ProjectSecretWriteReport(string RunId, string Line);

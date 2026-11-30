namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: the project-secrets run a write started and its line — names and operations, never a value.</summary>
internal sealed record ProjectSecretsAnswer(string RunId, string Line);

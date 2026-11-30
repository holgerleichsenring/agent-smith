namespace AgentSmith.Contracts.Models;

/// <summary>2026-11-30-9f35b: one place of a project that names a secret — the field, the name, where its value comes
/// from, and whether a project value shadows an installation one. Names no value.</summary>
public sealed record ProjectSecretReference(string Field, string Name, SecretSource Source, bool Shadows);

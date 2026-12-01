using AgentSmith.Contracts.Models;

namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-933dg: one secret a provider writes for a PoC — its namespace and name, its Kubernetes type
/// (<see cref="PocSecretTypes"/>), its entries (each value in a redacting holder) and the target's certificate PEM.
/// 2026-12-01-6f93: and the scope it is sealed under (<see cref="PocSecretScopes"/>).</summary>
public sealed record PocSecretOrder(
    string Namespace, string Name, string Type, IReadOnlyDictionary<string, SecretInput> Entries, string Certificate, string Scope);

namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-01-6f93: the Sealed Secrets scopes a target seals its PoCs' secret variables under —
/// pocs.targets[].secrets.scope. Strict binds each value to its namespace and the secret's name (the default, as before),
/// namespace-wide to the namespace only, cluster-wide to nothing: any namespace can decrypt it.</summary>
public static class PocSecretScopes
{
    public const string Strict = "strict";
    public const string NamespaceWide = "namespace-wide";
    public const string ClusterWide = "cluster-wide";

    public static IReadOnlyList<string> All { get; } = [Strict, NamespaceWide, ClusterWide];
}

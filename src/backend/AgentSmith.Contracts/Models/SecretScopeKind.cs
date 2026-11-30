namespace AgentSmith.Contracts.Models;

/// <summary>2026-11-30-9f35a: whose a stored secret value is.</summary>
public enum SecretScopeKind
{
    /// <summary>The installation's — a catalog secret.</summary>
    Installation,

    /// <summary>One PoC's — a variable of that PoC (2026-11-23-933dg).</summary>
    Poc,

    /// <summary>One project's — keyed by its config row (2026-11-30-9f35a).</summary>
    Project,
}

namespace AgentSmith.Contracts.Models;

/// <summary>2026-11-30-9f35b: where a project's reference to a secret takes its value from.</summary>
public enum SecretSource
{
    /// <summary>The project's own stored value.</summary>
    Project,

    /// <summary>The installation's — a catalog secret's environment variable or stored value.</summary>
    Installation,

    /// <summary>A stored value exists but does not open (the project's own, or the installation's).</summary>
    Unreadable,

    /// <summary>No value anywhere.</summary>
    Missing,
}

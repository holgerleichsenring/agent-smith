using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Contracts.Naming;

/// <summary>2026-12-02-ab71c: <see cref="ProductEnvironment"/>'s rule applied to this process's environment.</summary>
public static class ProductVariables
{
    /// <summary>The CODEABLY_ variable <paramref name="name"/>; as the environment holds it.</summary>
    public static string? Get(string name) => ProductEnvironment.Get(name, Environment.GetEnvironmentVariable);
}

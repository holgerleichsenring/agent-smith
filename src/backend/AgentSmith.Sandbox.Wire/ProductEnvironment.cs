namespace AgentSmith.Sandbox.Wire;

/// <summary>
/// 2026-12-02-ab71c: the one reader of codeably's own environment variables, every one spelled with <see cref="Prefix"/>.
/// 2026-12-02-01f0b: the old AGENTSMITH_ spellings are no longer read and nothing warns about them; the upgrade
/// checklist names every rename.
/// <para>
/// Lives in Sandbox.Wire because the sandbox agent reads it too and references nothing above Wire; the rule takes the
/// environment as a function (Wire itself reads no variable), and <c>ProductVariables</c> in Contracts applies it to
/// this process.
/// </para>
/// </summary>
public static class ProductEnvironment
{
    public const string Prefix = "CODEABLY_";

    /// <summary>The value of <paramref name="name"/> in <paramref name="environment"/>, as the environment holds it.</summary>
    public static string? Get(string name, Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment(name);
    }
}

namespace AgentSmith.Contracts.Models;

/// <summary>2026-11-30-9f35b: a reference's source, and whether a project value shadows an installation one. Names no value.</summary>
public sealed record SecretSourceAnswer(SecretSource Source, bool Shadows)
{
    public static SecretSourceAnswer Missing { get; } = new(SecretSource.Missing, false);
}

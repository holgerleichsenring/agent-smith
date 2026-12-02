namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-11-23-c81ee: why the lifetime pass started a run — the seed ContextKeys.PocLifetimeCase carries it into the run.
/// 2026-12-02-765fc: one case is left. An expired PoC with a deployment gets its deployment deleted (<see cref="Expiry"/>),
/// whether its owner saw a reminder or not; the PoC itself stays. Nothing deletes a whole PoC automatically.
/// </summary>
public static class PocLifetimeCases
{
    public const string Expiry = "expiry";

    public static IReadOnlyList<string> All { get; } = [Expiry];

    public static bool IsCase(string? text) => text is not null && All.Contains(text, StringComparer.Ordinal);

    /// <summary>The act (PocActKinds) a case is carried out by: Delete deployment.</summary>
    public static string ActOf(string lifetimeCase) => PocActKinds.Delete;
}

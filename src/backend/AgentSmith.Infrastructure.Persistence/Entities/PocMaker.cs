namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-01-9351b: a co-maker of a PoC — someone besides its owner who works on it. A co-maker does what the owner does
/// except delete the PoC and change who makes it. Added and removed by the owner or pocs.admin; times are UTC ticks.
/// </summary>
public sealed class PocMaker : EntityBase
{
    public long Id { get; set; }

    public long PocId { get; set; }

    /// <summary>The person's principal, the same value as Poc.Owner (SpecDialogOwnership.PrincipalOf: the 'sub').</summary>
    public string Principal { get; set; } = string.Empty;

    /// <summary>What the person is called, as the installation saw them sign in.</summary>
    public string Name { get; set; } = string.Empty;

    public long AddedAtTicks { get; set; }

    /// <summary>Who added them, by name.</summary>
    public string AddedBy { get; set; } = string.Empty;
}

namespace AgentSmith.Contracts.Commands;

/// <summary>2026-12-01-bfd2a: the step of a poc-transfer run.</summary>
public static partial class CommandNames
{
    /// <summary>Copies a PoC's committed code onto a branch of a project's repo and records the transfer.</summary>
    public const string PocTransfer = "PocTransferCommand";
}

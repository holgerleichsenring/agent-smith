namespace AgentSmith.Contracts.Commands;

/// <summary>2026-12-02-765fb: the last step of a poc-remove run.</summary>
public static partial class CommandNames
{
    /// <summary>Deletes a PoC whose deployment is gone: its stored secrets, its source branch, its uploads and picture,
    /// its audit, revisions and makers, and its row.</summary>
    public const string PocRemove = "PocRemoveCommand";
}

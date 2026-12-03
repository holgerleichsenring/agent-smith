namespace AgentSmith.Contracts.Commands;

/// <summary>2026-11-17-f3a8a: the steps of the runs on the installation itself.</summary>
public static partial class CommandNames
{
    /// <summary>One turn of the admin assistant: its master's loop over the installation's own records and settings.</summary>
    public const string AdminAssistantTurn = "AdminAssistantTurnCommand";

    /// <summary>2026-11-17-f3a8c: applies an approved set of configuration changes through the Config studio's store.</summary>
    public const string ApplyConfigChanges = "ApplyConfigChangesCommand";

    /// <summary>2026-11-17-f3a8d: seals, deletes or re-wraps an installation secret value in the secret store.</summary>
    public const string WriteSecret = "WriteSecretCommand";

    /// <summary>2026-11-30-9f35a: writes a project's own secret values under its scope, for the person the route let write them.</summary>
    public const string WriteProjectSecrets = "WriteProjectSecretsCommand";

    /// <summary>2026-11-29-c7c2f: applies one confirmed admin repair — a queue entry, a series or a transcript.</summary>
    public const string ApplyRepair = "ApplyRepairCommand";

    /// <summary>2026-12-03-2ab4d: drafts a theme DESIGN.md from screenshots on the admin agent, checked by the theme rule.</summary>
    public const string ReadThemeFromImages = "ReadThemeFromImagesCommand";
}

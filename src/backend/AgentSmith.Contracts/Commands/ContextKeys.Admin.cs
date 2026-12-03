namespace AgentSmith.Contracts.Commands;

/// <summary>2026-11-17-f3a8c: the keys of the runs on the installation.</summary>
public static partial class ContextKeys
{
    /// <summary>The configuration changes an admin turn drafted, continued from the proposal awaiting a decision.</summary>
    public const string AdminConfigDraft = "AdminConfigDraft";

    /// <summary>A config run's request: the changes and the person who applied them.</summary>
    public const string ConfigChangeRequest = "ConfigChangeRequest";

    /// <summary>A config run's report slot, read back by the server after the run.</summary>
    public const string ConfigApplyReport = "ConfigApplyReport";

    /// <summary>2026-11-17-f3a8d: a secret run's request — never serialized into a checkpoint, removed once sealed.</summary>
    public const string SecretWriteRequest = "SecretWriteRequest";

    /// <summary>2026-11-17-f3a8d: a secret run's report slot.</summary>
    public const string SecretWriteReport = "SecretWriteReport";

    /// <summary>2026-11-30-9f35a: a project-secrets run's seed (ProjectSecretWrite) — in memory only, never checkpointed.</summary>
    public const string ProjectSecretWrite = "ProjectSecretWrite";

    /// <summary>2026-11-30-9f35d: the project secrets this run asked for by a secret question (names only) — its commands get
    /// them in their environment without a sandbox.secrets declaration. Checkpointed with the question.</summary>
    public const string AskedSecrets = "AskedSecrets";

    /// <summary>2026-11-30-9f35a: a project-secrets run's report slot.</summary>
    public const string ProjectSecretReport = "ProjectSecretReport";

    /// <summary>2026-11-29-c7c2f: a repair run's request — kind, target, reason, person and the confirmed digest.</summary>
    public const string RepairRequest = "RepairRequest";

    /// <summary>2026-11-29-c7c2f: a repair run's report slot.</summary>
    public const string RepairReport = "RepairReport";

    /// <summary>2026-12-03-2ab4d: a theme-read run's screenshots (IReadOnlyList&lt;DialogImage&gt;) — in memory only, never
    /// checkpointed, removed once read.</summary>
    public const string ThemeReadImages = "ThemeReadImages";
}

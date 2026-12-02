namespace AgentSmith.Contracts.Commands;

public static partial class PipelinePresets
{
    /// <summary>
    /// The presets a TICKET can route to — what the configuration form offers on the value side
    /// of a label rule and as a default pipeline.
    /// <para>
    /// The ones left out are excluded by the PROPERTY that makes them unreachable rather than by
    /// name: the design conversation's run is launched with a transcript and a reply slot only a
    /// host supplies, which a label-routed run has no way to provide; 2026-10-26-bdd0a: the spec
    /// derivation moves no ticket status, so a ticket routed to it would stay where the poller
    /// claims it and be derived again on every poll. Project initialisation is NOT in that set: a
    /// label starts it on the ticket's branch like any other preset.
    /// </para>
    /// <para>
    /// It is assigned in the static constructor over in the main file, never here: a field
    /// initializer in a partial file runs in an order the C# spec does not fix, and this one
    /// reads <see cref="Names"/>.
    /// </para>
    /// </summary>
    public static IReadOnlyList<string> Routable { get; private set; } = [];

    /// <summary>True for a preset whose run is launched with context no ticket carries, so a
    /// label map or a default pipeline naming it routes a ticket to a run that cannot start.</summary>
    public static bool NeedsHostContext(string pipelineName) =>
        string.Equals(pipelineName, SpecDialogName, StringComparison.OrdinalIgnoreCase)
        || string.Equals(pipelineName, FileName, StringComparison.OrdinalIgnoreCase)
        || string.Equals(pipelineName, SeriesRunName, StringComparison.OrdinalIgnoreCase) // 2026-11-17-0207a
        || string.Equals(pipelineName, SeriesVerifyName, StringComparison.OrdinalIgnoreCase) // 2026-11-17-0207d
        || HostActSteps.ContainsKey(pipelineName) || InstallationSteps.ContainsKey(pipelineName);

    // 2026-11-17-e061a: the runs that act on a filed ticket, launched by the server with a request and an outcome slot.
    private const string HostActReason = "its run acts on a filed ticket with a request only the server's act supplies "
        + "(the ticket page or a conversation), so a ticket routed to it fails when it starts";

    /// <summary>Why a label cannot start this preset, in the words a configuration finding uses;
    /// null for a preset a ticket can be routed to.</summary>
    public static string? NotRoutableBecause(string pipelineName) =>
        NotRoutable.GetValueOrDefault(pipelineName) ?? (HostActSteps.ContainsKey(pipelineName) ? HostActReason : null)
        ?? (InstallationSteps.ContainsKey(pipelineName) ? InstallationReason : null); // 2026-11-17-f3a8a

    // 2026-11-23-c81ed: the PoC lifecycle acts.
    private const string PocActReason = "it changes a PoC's desired state an owner chose on its detail page, and the server starts it";

    private static readonly Dictionary<string, string> NotRoutable = new(StringComparer.OrdinalIgnoreCase)
    {
        [SpecDialogName] = "its run needs a design conversation's transcript and reply slot, which only the chat "
            + "or the dashboard supplies, so a ticket routed to it fails when it starts",
        [SpecDeriveName] = "a spec derivation moves no ticket status, so the poller would derive the same ticket "
            + "again on every poll; start it from the ticket page or the ticket's conversation",
        [FileName] = "its run needs an approved proposal and a report slot, which only a design conversation's approval "
            + "supplies, so a ticket routed to it fails when it starts",
        [RefreshBaseName] = "it refreshes one open pull request after a landing, and the server starts it", // 2026-11-17-023fb
        [SeriesRunName] = "it beats a series run a filing opened, and the server starts it with the series' id", // 0207a
        [SeriesVerifyName] = "it checks a series whose tickets all landed, and the series' beat starts it", // 0207d
        [DeployName] = "it delivers a version to an environment a person chose, and the server starts it", // 2026-11-18-3863c
        [PocDeployName] = "it takes in a PoC archive a person uploaded, and the server starts it at the import", // 2026-11-23-933db
        [PocVariablesName] = "it writes a PoC's variables a person entered, and the server starts it in memory", // 933dg
        [ProjectSecretsName] = "it writes a project's secret values a person entered, and the server starts it in memory", // 9f35a
        [PocStopName] = PocActReason, [PocStartName] = PocActReason, [PocRollbackName] = PocActReason, // 2026-11-23-c81ed
        [PocApplyName] = PocActReason, [PocDeleteName] = PocActReason, [PocRemoveName] = PocActReason, [PocExtendName] = "it extends a PoC an owner chose on its detail page, and the server starts it", // c81ee
        [PocTransferName] = "it hands a PoC an admin chose on its detail page to a project, and the server starts it", // 2026-12-01-bfd2a
        [BranchCleanupName] = "it sweeps a project's repositories, not a ticket, and the server starts it every "
            + "branch_cleanup.interval_seconds", // 2026-11-17-713ec
    };
}

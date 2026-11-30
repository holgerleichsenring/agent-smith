namespace AgentSmith.Contracts.Commands;

public static partial class PipelinePresets
{
    /// <summary>2026-11-17-713ea: the init preset's name. Whether a run is an init is read from it,
    /// never from a flag its door passes, so every door — dashboard, chat, CLI, a tracker label —
    /// starts the same run.</summary>
    public const string InitProjectName = "init-project";

    /// <summary>2026-11-17-713ea: true for the init preset, whatever the casing.</summary>
    public static bool IsInit(string? pipelineName) =>
        string.Equals(pipelineName, InitProjectName, StringComparison.OrdinalIgnoreCase);

    // p0130c: InitProject migrates from BootstrapProjectHandler to SkillRound dispatch.
    // AnalyzeCode populates ProjectMap; PublishProjectLanguage maps PrimaryLanguage to
    // the typed project_language enum; LoadSkills loads the bootstrap-* producers from
    // skills/coding/; BootstrapDispatch deterministically emits exactly one SkillRound
    // for the matching skill (csharp/node/python/generic-bootstrap). The skill writes
    // .codeably/context.yaml + principles.md via WriteFile (path-write-guard
    // restricts writes to those two paths); InitCommit then commits the new files.
    //
    // p0161d: BootstrapDiscover slots immediately before BootstrapDispatch. It runs the
    // read-only project-discovery skill once per repo to enumerate components with
    // evidence; Dispatch then fans out one BootstrapRound per (repo, component).
    // 2026-09-23-9bb2: a re-init runs that same round — the contexts the repository
    // already declares go into the prompt as prior art instead of standing in for the
    // answer, so the preset shape stays static and nothing here is conditional.
    public static readonly IReadOnlyList<string> InitProject =
    [
        CommandNames.LoadCatalog,
        CommandNames.PipelineNameInitializer,
        CommandNames.FetchTicket,                // p0322a: ticket-triggered init runs carry the ticket title (+ comments/attachments) like fix-bug; no-ops on ticketless CLI runs
        CommandNames.CheckoutSource,
        CommandNames.MoveMetaDirectory,          // 2026-11-30-de1eb: the retired methodology directory moves first, as its own commit
        CommandNames.AnalyzeCode,                // populates ProjectMap
        CommandNames.PublishProjectLanguage,     // p0130c: ProjectMap.PrimaryLanguage → project_language enum
        CommandNames.LoadSkills,                 // populates AvailableRoles
        CommandNames.BootstrapDiscover,          // p0161d: read-only component enumeration (per repo)
        CommandNames.BootstrapDispatch,          // p0130c/p0161d: fans out BootstrapRound per (repo, component)
        CommandNames.WriteRunResult,
        CommandNames.InitCommit,
        CommandNames.PrCrossLink, // p0158c: multi-repo init pass-2 (no-op for single-PR runs)
        CommandNames.InitComplete, // p0490: LAST — the cross-link pass must land before a PR closes
    ];
}

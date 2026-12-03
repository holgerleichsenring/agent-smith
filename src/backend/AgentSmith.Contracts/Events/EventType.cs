namespace AgentSmith.Contracts.Events;

public enum EventType
{
    RunStarted = 0,
    RunFinished = 1,
    SandboxCreated = 2,
    SandboxDisposed = 3,
    StepStarted = 4,
    StepFinished = 5,
    DecisionLogged = 10,
    GateChecked = 11,
    TriageRoute = 12,
    LlmCallStarted = 13,
    LlmCallFinished = 14,
    SandboxCommand = 20,
    SandboxOutput = 21,
    SandboxResult = 22,
    ToolCall = 23,
    ToolResult = 24,
    L1StepDetail = 25,
    // p0184: ticket detail event (L1Run tier): title, description, state, labels, attachment
    // count — fills the Fetch-ticket step body and feeds RunSnapshot.TicketTitle.
    TicketFetched = 26,
    // p0205: per-run catalog binding (version/source/url/counts/from-cache), emitted by the visible LoadCatalog step.
    // Distinct from the system-scoped SkillCatalogLoadedEvent on the System page.
    CatalogLoaded = 27,
    // p0223: per-repo outcome of the commit/PR step — opened (with URL),
    // no-changes (benign, no PR needed), or a genuine failure (with reason).
    // Lets the run detail render a meaningful outcome instead of a raw red
    // "git commit · exit 1" for repos that simply had nothing to commit.
    PullRequestOutcome = 28,
    CatalogIssue = 30,
    // p0316: the master refused a ticket-embedded instruction (out-of-scope /
    // destructive / prompt-injection). One event per ignored instruction (quote +
    // reason) for the dashboard + audit trail; also persisted in result.md.
    TicketInstructionIgnored = 31,
    // p0177: L2SubAgent events (60-range — kept apart from L2Orchestrator, grouped on the wire).
    SubAgentSpawned = 60,
    SubAgentObservation = 61,
    SubAgentFinding = 62,
    SubAgentFileWritten = 63,
    SubAgentToolCall = 64,
    SubAgentCompleted = 65,
    // 2026-11-18-c8e2d: what a master wrote to a child, or sent back to a finished one.
    SubAgentMessaged = 66,
    // p0200: an operator or watchdog cancel, landed on the run stream so late-subscribing dashboards
    // see it was asked; RunFinished follows once the executor returns.
    RunCancelRequested = 70,
    // p0201: sandbox container died unexpectedly (docker daemon lost it, OOM kill, manual rm, network partition).
    // SandboxLivenessWatcher publishes after the docker-inspect probe confirms the container is truly gone, just
    // before signalling the per-run CTS. ContainerState tells "Exited(137)" from "container missing".
    SandboxVanished = 71,
    // p0327: a run parked on a DialogQuestion past the hot-wait threshold. Carries the serialized checkpoint (pending
    // question + step cursor + pipeline context) so the server-side projector can persist it — the event stream is
    // the only DB channel a spawned orchestrator has.
    RunCheckpointed = 72,
    // p0328: the ratification outcome of the expectation negotiation
    // (verbatim/edited/rejected/unratified + edit distance). Carries the
    // draft + ratified ExpectationDraft JSON so the server-side projector
    // can persist the RunExpectation row — the event stream is the only
    // DB channel a spawned orchestrator has. Nothing emits it any more; it stays so archived trails decode.
    ExpectationRatified = 73,
    // p0344b: the run-story snapshot at run end — the progress ledger + the acceptance dispositions as camelCase wire
    // JSON. The server-side applier persists both onto the run row (ProgressLedgerJson / AcceptanceJson) so the run
    // detail serves the REAL story; the event stream is the only DB channel a spawned orchestrator has.
    RunStoryRecorded = 74,
    // p0357: the run's resolved cost budget (complexity tier + cap USD/tokens), published by ScopeRepos at step ~4 —
    // persisted onto the run row so the dashboard can render spent/cap from early in the run.
    RunBudgetResolved = 75,
    // p0374a: the per-entry transitions of one accepted update_progress call —
    // entry, from-state, to-state, cause, master pass. The ledger snapshot on the
    // run row is overwritten by every flush, so the SNAPSHOT cannot carry history;
    // the trail can, and a record of what happened staying a record is the one job
    // p0393 left the ledger.
    LedgerTransitionsRecorded = 76,
    // p0405: the executor's live command list from a given step onwards — published when the list is
    // established and again on every splice, so the run detail can say what is still COMING, not how many are left.
    PipelineStepsPlanned = 77,
    // p0413: the SHAPE of the work as the scope classifier stated it (deterministic transformation / judgement /
    // mixed) plus its one-line reason — the signal that decides how the ticket is cut, persisted on the run row so
    // the run view can show why it got the process it got.
    RunWorkShapeResolved = 78,
    // p0466: a spec of the derived sequence changed standing (selected /
    // through / stopped). Projected into the RunSpec row so a finished spec
    // is addressable after the run — the spec used to survive only as a
    // "p19213a: " prefix on a step name.
    SpecStateChanged = 79,
    // p0466: the executed spec as WriteSpecRecord wrote it, mirrored into the artifact store for a spec whose sandbox and branch are gone.
    SpecRecorded = 80,
    // 2026-09-17-042eh: what a fresh reviewer found in the spec's own diff, as JSON — its own event and
    // artifact row, because the record body carries the findings as prose and 042ej reads them as data.
    SpecReviewed = 81,
    // 2026-10-01-7f7ae: a design_read Figma answered — source, file, node and the version read.
    DesignRead = 82,
    // 2026-10-13-9a59d: a spec set was published — the revision and approval an attempt worked from.
    SpecSetPublished = 83,
    // 2026-10-13-9a59f: one master pass of a spec ended — why it opened and ended, and its verdicts.
    MasterPassEnded = 84,
    // 2026-10-13-9a59g: a hand-back's posted words, every review of a derived cut; 8762e: one spec review answer.
    SpecHandedBack = 85,
    SpecCutReviewed = 86,
    SpecReviewRound = 87,
    DefaultDecisionTaken = 88,
    // 2026-10-25-9324b: the memories a spec relied on, or one a master disputed.
    MemoryUseRecorded = 89,
    // 2026-11-10-d854c: one step a design turn reported, kept on its run so it is readable after the turn.
    DialogActivity = 90,
    // 2026-11-17-d6fbc: one verify pass as data — stages per repository, stale derivations; 3863f: a deploy's pull request or pipeline run, followed by the server.
    VerifyPassRecorded = 91,
    DeployDelivered = 92,
    // 2026-11-22-e812: the run rewrote its ticket's text from the approved specs; 933db: a poc-deploy run validated a PoC revision; 933dc: one lifted a block; c81eb: one committed it to the deploy folder; c81ed: a lifecycle act committed; 098f: a run pushed a head (BranchPushed); 2ab4d: a theme-read run drafted a DESIGN.md (ThemeDraftRead).
    TicketTextRewritten = 93,
    PocImported = 94,
    PocOverruled = 95,
    PocDeployed = 96,
    PocActed = 97,
    BranchPushed = 98,
    ThemeDraftRead = 99,
}

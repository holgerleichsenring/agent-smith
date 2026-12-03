// p0169f: TypeScript mirror of the C# RunEvent record family in
// AgentSmith.Contracts.Events. Hand-maintained — regenerate via
// `pnpm gen:hub-events` after editing the C# records.

export enum EventType {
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
  TicketFetched = 26,
  CatalogLoaded = 27,
  PullRequestOutcome = 28,
  CatalogIssue = 30,
  TicketInstructionIgnored = 31,
  SubAgentSpawned = 60,
  SubAgentObservation = 61,
  SubAgentFinding = 62,
  SubAgentFileWritten = 63,
  SubAgentToolCall = 64,
  SubAgentCompleted = 65,
  SubAgentMessaged = 66,
  RunCancelRequested = 70,
  SandboxVanished = 71,
  RunCheckpointed = 72,
  ExpectationRatified = 73,
  RunStoryRecorded = 74,
  RunBudgetResolved = 75,
  LedgerTransitionsRecorded = 76,
  PipelineStepsPlanned = 77,
  RunWorkShapeResolved = 78,
  SpecStateChanged = 79,
  SpecRecorded = 80,
  SpecReviewed = 81,
  DesignRead = 82,
  SpecSetPublished = 83,
  MasterPassEnded = 84,
  SpecHandedBack = 85,
  SpecCutReviewed = 86,
  SpecReviewRound = 87,
  DefaultDecisionTaken = 88,
  MemoryUseRecorded = 89,
  DialogActivity = 90,
  VerifyPassRecorded = 91,
  // 2026-11-18-3863f: a deploy delivered its pull request or started its pipeline.
  DeployDelivered = 92,
  TicketTextRewritten = 93,
  PocImported = 94,
  PocOverruled = 95,
  PocDeployed = 96,
  PocActed = 97,
  // 2026-11-25-098f: a run pushed a head of its branch.
  BranchPushed = 98,
  // 2026-12-03-2ab4d: a theme-read run drafted a DESIGN.md from screenshots.
  ThemeDraftRead = 99,
}

interface RunEventBase {
  runId: string;
  type: EventType;
  timestamp: string;
  /** p0388a: the pipeline step the event was produced in; null outside any step and on older payloads. */
  originStepIndex?: number | null;
}

export interface RunStartedEvent extends RunEventBase {
  type: EventType.RunStarted;
  trigger: string;
  pipeline: string;
  repos: string[];
  startedAt: string;
  /** p0186: agent display label ("type/model"). Null for pre-p0186 events. */
  agentName: string | null;
  /** p0275: the pipeline's known ordered step labels. The execution tree seeds
   *  its step rail from this so early steps survive event-buffer eviction.
   *  Absent on pre-p0275 events → event-only step list. */
  plannedSteps?: string[] | null;
  /** p0320c: resolved project name + tracker platform, stamped onto the run row
   *  for the capacity-queue TOCTOU backstop. Absent on pre-p0320c events. */
  project?: string | null;
  platform?: string | null;
}

export interface RunFinishedEvent extends RunEventBase {
  type: EventType.RunFinished;
  status: string;
  prUrl: string | null;
  summary: string;
  finishedAt: string;
  /** p0176b: pipeline-aggregate cost from PipelineCostTracker at run end. */
  costUsd: number | null;
  /** 2026-10-16-86e6a: why the run ended, as its producer recorded it; absent when unclassified. */
  endKind?: string | null;
  /** 2026-11-16-f3fba: the refusal's subject and the setting that lifts it; absent when none was named. */
  endDetail?: EndDetail | null;
}

/** 2026-11-16-f3fba: what a refusal is about and the setting that lifts it (the server's EndDetail). */
export interface EndDetail {
  /** What the refusal is about, e.g. "Image node:22-bookworm (context default)". */
  subject: string;
  /** The repositories it concerns; empty when none in particular. */
  repos: string[];
  /** The setting to change, as the settings page names it; null when no setting helps. */
  control: string | null;
  /** The value that lifts the refusal; null when no setting helps. */
  setTo: string | null;
  /** The dashboard page that holds the control; null when there is none. */
  settingsPath: string | null;
  /** 2026-11-16-f3fbc: the run's branch a bootstrap read covered; absent or null when it had none. */
  branch?: string | null;
  /** 2026-11-16-f3fbc: the parent ticket a slice's base was read from; absent or null for every other run. */
  parentTicketId?: string | null;
  /** 2026-11-23-31dca: each repository's parent where a stacked run's repos are cut from different branches. */
  parentsPerRepo?: Record<string, string> | null;
}

export interface SandboxCreatedEvent extends RunEventBase {
  type: EventType.SandboxCreated;
  repo: string;
  image: string;
  language: string | null;
  /** p0332: the pod's Kubernetes memory-request quantity (e.g. "1Gi").
   *  Additive trailing optional — null/absent on pre-p0332 events. */
  memoryRequest?: string | null;
}

export interface SandboxDisposedEvent extends RunEventBase {
  type: EventType.SandboxDisposed;
  repo: string;
  exitCode: number | null;
  /** 2026-10-13-9a59i: what the backend read before the release — 'running' | 'exited' | 'gone';
   *  null when it has no process to read. */
  exitState: string | null;
  oomKilled: boolean | null;
}

export interface StepStartedEvent extends RunEventBase {
  type: EventType.StepStarted;
  stepIndex: number;
  stepName: string;
  totalSteps: number;
  /** p0203: operator-facing label from CommandDisplayNames; null for
   *  pre-p0203 producers — consumers fall back to stepName. */
  displayName: string | null;
  /** p0466: the derived spec this step belongs to, stated by the producer.
   *  Null outside any spec and on pre-p0466 producers. */
  specId?: string | null;
}

export interface StepFinishedEvent extends RunEventBase {
  type: EventType.StepFinished;
  stepIndex: number;
  status: string;
  durationMs: number;
  reason: string | null;
}

export interface DecisionLoggedEvent extends RunEventBase {
  type: EventType.DecisionLogged;
  category: string;
  chose: string;
  over: string | null;
  reason: string;
  /** p0466: the spec the decision was taken in, from the producer's ambient
   *  step frame. Null outside any spec and on pre-p0466 producers. */
  specId?: string | null;
}

export interface GateCheckedEvent extends RunEventBase {
  type: EventType.GateChecked;
  gate: string;
  passed: boolean;
  reason: string;
}

export interface TriageRouteEvent extends RunEventBase {
  type: EventType.TriageRoute;
  skill: string;
  role: string;
  confidence: number;
}

export interface LlmCallStartedEvent extends RunEventBase {
  type: EventType.LlmCallStarted;
  model: string;
  role: string;
  promptHash: string;
  /** p0176a: phase (string form of SkillExecutionPhase) from the ambient CallScope. */
  phase: string | null;
  /** p0176a: repo name from the ambient CallScope on multi-repo runs. */
  repoName: string | null;
}

export interface LlmCallFinishedEvent extends RunEventBase {
  type: EventType.LlmCallFinished;
  model: string;
  role: string;
  tokensIn: number;
  tokensOut: number;
  costUsd: number;
  durationMs: number;
  /** p0176a: phase (string form of SkillExecutionPhase) from the ambient CallScope. */
  phase: string | null;
  /** p0176a: repo name from the ambient CallScope on multi-repo runs. */
  repoName: string | null;
  /** p0323: prompt tokens served from the provider cache. Optional — events
   *  persisted before p0323 lack the field; treat undefined as 0. */
  cachedTokensIn?: number;
  /** p0323: prompt tokens written to the provider cache this call. */
  cacheCreationTokensIn?: number;
  /** p0363: portion of durationMs spent waiting on the client-side TPM/RPM
   *  rate limiter (0 = passed without queueing; absent on pre-p0363 events). */
  throttleWaitMs?: number;
  /** 2026-11-09-0620a: the stored prompt of this call, and how many tools it offered. */
  promptId?: string | null;
  toolCount?: number;
  /** 2026-11-25-9992k: the share of tokensOut spent reasoning; absent on older events. */
  reasoningTokensOut?: number;
}

export interface SandboxCommandEvent extends RunEventBase {
  type: EventType.SandboxCommand;
  repo: string;
  command: string;
  argsLength: number;
  /** p0175-fix: producer-curated one-liner (≤120 chars), null when unsafe to surface. */
  summary: string | null;
  /** p0357: backend-classified tree mutation — WriteFile steps AND mutating shell
   *  commands (perl -i, cat > f, git apply, …). Absent on pre-p0357 events. */
  isWrite?: boolean;
}

export interface SandboxOutputEvent extends RunEventBase {
  type: EventType.SandboxOutput;
  repo: string;
  stream: "stdout" | "stderr";
  line: string;
  batchSeq: number;
}

export interface SandboxResultEvent extends RunEventBase {
  type: EventType.SandboxResult;
  repo: string;
  command: string;
  exitCode: number;
  durationMs: number;
  /** p0495: the agent killed this command at its limit. Absent on pre-p0495 events —
   *  which is why exit -1 alone can never tell a timeout from a command that never ran. */
  timedOut?: boolean;
  /** p0495: the limit that killed it, in seconds. 0/absent when it did not time out. */
  timeoutSeconds?: number;
}

export interface ToolCallEvent extends RunEventBase {
  type: EventType.ToolCall;
  tool: string;
  argsLength: number;
  /** p0175-fix: producer-curated one-liner (≤120 chars), null when unsafe to surface. */
  summary: string | null;
  /** p0222: the agent's one-sentence intent narration for the turn this tool call belongs to. */
  intent: string | null;
  /** p0176a: role from the ambient CallScope so per-skill tool activity is attributable. */
  role: string | null;
  /** p0176a: phase (string form of SkillExecutionPhase) from the ambient CallScope. */
  phase: string | null;
  /** p0176a: repo name from the ambient CallScope on multi-repo runs. */
  repoName: string | null;
  /**
   * p0361: occurrence number of this exact invocation (tool + identical args)
   * within the current skill call. 1 = first time; ≥2 = the agent repeated
   * work it already did. Optional: servers older than p0361 don't emit it.
   */
  repeat?: number;
}

export interface ToolResultEvent extends RunEventBase {
  type: EventType.ToolResult;
  tool: string;
  ok: boolean;
  resultLength: number;
  errorMessage: string | null;
  /** p0176a: role from the ambient CallScope so per-skill tool activity is attributable. */
  role: string | null;
  /** p0176a: phase (string form of SkillExecutionPhase) from the ambient CallScope. */
  phase: string | null;
  /** p0176a: repo name from the ambient CallScope on multi-repo runs. */
  repoName: string | null;
}

export interface L1StepDetailEvent extends RunEventBase {
  type: EventType.L1StepDetail;
  stepIndex: number;
  origin: string;
  detail: string;
}

export interface TicketFetchedEvent extends RunEventBase {
  type: EventType.TicketFetched;
  ticketId: string;
  title: string;
  description: string;
  state: string;
  labels: string[];
  attachmentCount: number;
  source: string;
  /** 2026-10-08-0781: when the run began reading the ticket and its pull requests (the rework cutoff). */
  actsReadAt?: string | null;
  /** 2026-10-13-9a59d: the act this attempt served. */
  cause?: AttemptCause | null;
  /** 2026-10-13-9a59d: fingerprint of the ticket text the attempt saw. */
  ticketFingerprint?: string | null;
  /** 2026-10-13-9a59d: where the ticket opens in its tracker. */
  webUrl?: string | null;
  /** 2026-10-13-9a59g: the ticket's acceptance criteria as text; null when it states none. */
  acceptanceCriteria?: string | null;
}

/** 2026-10-13-9a59d: where the act an attempt served was made. Mirrors C# AttemptSource. */
export interface AttemptSource {
  /** comment | review | command | status | conversation (2026-10-13-9a59m: id = the session) */
  kind: string;
  url?: string | null;
  id?: string | null;
  detail?: string | null;
}

/** 2026-10-13-9a59d: why an attempt began. Mirrors C# AttemptCause. */
export interface AttemptCause {
  /** ticket_comment | pull_request | status_move | requested | retrigger | pickup | operator (2026-10-13-9a59m) */
  channel: string;
  actor?: string | null;
  at?: string | null;
  source?: AttemptSource | null;
}

/**
 * p0205: per-run catalog binding emitted by the visible Load-catalog step —
 * what THIS run resolved the skill catalog to. Mirrors C# CatalogLoadedEvent.
 */
export interface CatalogLoadedEvent extends RunEventBase {
  type: EventType.CatalogLoaded;
  version: string;
  source: string;
  sourceUrl: string;
  conceptCount: number;
  skillsLoaded: number;
  mastersCount: number;
  fromCache: boolean;
  durationMs: number;
  // p0210: alphabetically-sorted catalog inventories this run bound to.
  // Absent on runs that landed before p0210 — consumers fall back to counts.
  skillNames?: string[];
  masterNames?: string[];
  conceptNames?: string[];
}

export interface CatalogIssueEvent extends RunEventBase {
  type: EventType.CatalogIssue;
  severity: string;
  source: string;
  category: string;
  message: string;
}

/**
 * p0223: per-repo outcome of the commit/PR step. status is
 * "opened" | "no_changes" | "failed"; url carries the created PR when opened;
 * reason carries the real failure reason when failed.
 */
export interface PullRequestOutcomeEvent extends RunEventBase {
  type: EventType.PullRequestOutcome;
  repo: string;
  status: PullRequestStatus;
  url: string | null;
  reason: string | null;
  /** 2026-11-27-ecf2b: code (true), only the spec record (false), unknown (null). */
  carriesCode?: boolean | null;
}

/**
 * p0316: the master refused a ticket-embedded instruction (out-of-scope /
 * destructive / prompt-injection). One event per ignored instruction.
 */
export interface TicketInstructionIgnoredEvent extends RunEventBase {
  type: EventType.TicketInstructionIgnored;
  quote: string;
  reason: string;
}

export interface SubAgentSpawnedEvent extends RunEventBase {
  type: EventType.SubAgentSpawned;
  subAgentId: string;
  name: string;
  activity: string;
  parentSubAgentId: string | null;
  inheritedContextHash: string;
}

export interface SubAgentObservationEvent extends RunEventBase {
  type: EventType.SubAgentObservation;
  subAgentId: string;
  text: string;
}

export interface SubAgentFindingEvent extends RunEventBase {
  type: EventType.SubAgentFinding;
  subAgentId: string;
  severity: string;
  title: string;
  detail: string;
}

export interface SubAgentFileWrittenEvent extends RunEventBase {
  type: EventType.SubAgentFileWritten;
  subAgentId: string;
  path: string;
  bytes: number;
}

export interface SubAgentToolCallEvent extends RunEventBase {
  type: EventType.SubAgentToolCall;
  subAgentId: string;
  toolName: string;
  argsSummary: string | null;
}

export interface SubAgentCompletedEvent extends RunEventBase {
  type: EventType.SubAgentCompleted;
  subAgentId: string;
  status: string;
  observationsCount: number;
  findingsCount: number;
  filesWrittenCount: number;
  toolCalls: number;
  costUsd: number;
}

/** 2026-11-18-c8e2d: what a master wrote to one of its children; `continued` when the child had finished and the
 *  message sent the work back to it. */
export interface SubAgentMessagedEvent extends RunEventBase {
  type: EventType.SubAgentMessaged;
  subAgentId: string;
  text: string;
  continued: boolean;
}

/**
 * p0200: emitted when an operator (POST /api/runs/{runId}/cancel) or the
 * PipelineRunWatchdog signals a cancel. RunSnapshot.cancelRequested flips
 * true so the dashboard card can render "cancelling…" until the terminal
 * RunFinished lands.
 */
export interface RunCancelRequestedEvent extends RunEventBase {
  type: EventType.RunCancelRequested;
  reason: string;
  requestedAt: string;
}

/**
 * p0201: emitted by SandboxLivenessWatcher when the sandbox container is
 * confirmed gone (heartbeat-missing > 3 ticks + docker-inspect verdict !=
 * Running). containerState distinguishes "Exited(137)" from "Gone".
 */
export interface SandboxVanishedEvent extends RunEventBase {
  type: EventType.SandboxVanished;
  jobId: string;
  repo: string;
  lastHeartbeatAt: string | null;
  reason: string;
  containerState: string;
  /** 2026-10-13-9a59i: the probe's exit facts; null when it had none. */
  exitCode: number | null;
  oomKilled: boolean | null;
}

/**
 * p0327: emitted when a run parks on a DialogQuestion past the hot-wait
 * threshold. Carries the serialized checkpoint for the server-side projector;
 * the dashboard reads the result via RunSnapshot (status waiting_for_input +
 * pendingQuestion), not from this event directly.
 */
export interface RunCheckpointedEvent extends RunEventBase {
  type: EventType.RunCheckpointed;
  project: string;
  ticketId: string;
  platform: string | null;
  pipeline: string;
  dialogueJobId: string;
  questionId: string;
  questionJson: string;
  remainingCommandsJson: string;
  contextJson: string;
  executionCount: number;
  askedAt: string;
  answerDeadlineAt: string;
}

/**
 * p0328: the ratification outcome of the run's expectation negotiation.
 * DraftJson/RatifiedJson are serialized ExpectationDraft payloads; the
 * server-side applier persists this as the RunExpectation row.
 */
export interface ExpectationRatifiedEvent extends RunEventBase {
  type: EventType.ExpectationRatified;
  draftJson: string;
  ratifiedJson: string;
  outcome: string;
  ratifiedBy: string;
  editDistance: number;
}

/**
 * p0344b: emitted by WriteRunResult with the run's story artifacts — the
 * progress ledger and the acceptance dispositions as serialized JSON. The
 * server-side projector persists them onto the run row; the dashboard reads
 * the result via RunSnapshot.progressLedger/acceptance (REST detail), not
 * from this event directly.
 */
export interface RunStoryRecordedEvent extends RunEventBase {
  type: EventType.RunStoryRecorded;
  progressLedgerJson: string | null;
  acceptanceJson: string | null;
}

/**
 * p0357: the run's resolved cost budget (complexity tier + cap), published by
 * ScopeRepos at step ~4. The applier persists it onto the run row; the live
 * snapshot folds it in so the dashboard renders spent/cap from early on.
 */
export interface RunBudgetResolvedEvent extends RunEventBase {
  type: EventType.RunBudgetResolved;
  tier: string;
  capUsd: number;
  capTokens: number;
}

/**
 * p0413: the SHAPE of the work as the scope classifier stated it — a
 * deterministic transformation, judgement, or mixed — with the one line that
 * says why. It decides how the ticket is CUT into specs, so the run view shows
 * it: an operator asking "why did this get three specs" reads the answer here.
 */
export interface RunWorkShapeResolvedEvent extends RunEventBase {
  type: EventType.RunWorkShapeResolved;
  shape: string;
  reason: string | null;
}

/**
 * p0374a: the per-entry transitions of one accepted update_progress call —
 * entry, from-state, to-state, cause, master pass. Trail-only: the run row's
 * ledger snapshot is overwritten by every flush and cannot hold history, so
 * this event IS the run's ledger history. transitionsJson is an array of
 * { entryId, activity, from, to, cause, pass }.
 */
export interface LedgerTransitionsRecordedEvent extends RunEventBase {
  type: EventType.LedgerTransitionsRecorded;
  transitionsJson: string;
}

/**
 * p0405: the executor announcing the steps it is going to run, from
 * firstStepIndex onwards — published when the command list is established and
 * again whenever a handler splices into it. stepsJson is an array of
 * { stepIndex, commandName, displayName, specId }. The run detail serves the
 * entries beyond the last executed step as the rail's planned tail.
 */
export interface PipelineStepsPlannedEvent extends RunEventBase {
  type: EventType.PipelineStepsPlanned;
  firstStepIndex: number;
  stepsJson: string;
}

/**
 * p0466: a spec of the derived sequence changed standing — selected, through,
 * or stopped. The server projects it into the run's RunSpec row, which is what
 * makes a spec addressable once it has ended. `state` mirrors the C#
 * SpecRunState enum (0 not started, 1 in progress, 2 done, 3 failed, 4 handed back, 5 superseded).
 */
export interface SpecStateChangedEvent extends RunEventBase {
  type: EventType.SpecStateChanged;
  specId: string;
  ordinal: number;
  title: string;
  state: number;
  verdict: string | null;
  /** 2026-10-13-9a59e: the spec's own acceptance (serialised AcceptanceView); null while it has none. */
  acceptanceJson?: string | null;
}

/**
 * p0466: the spec as it actually executed, as WriteSpecRecord wrote it into
 * the working tree. The server keeps a copy so a finished spec can be opened
 * after the branch is merged and the sandbox is gone.
 */
export interface SpecRecordedEvent extends RunEventBase {
  type: EventType.SpecRecorded;
  specId: string;
  body: string;
}

/**
 * 2026-09-17-042eh: what a fresh reviewer found in the spec's own diff. `reportJson` is a
 * serialised SpecReviewReport — an OBJECT, not the bare array it was before that spec was
 * reworked: `reviewed` false is NOT a clean review, it says nobody was asked, and `why` then
 * names which of the four reasons it was. 2026-09-17-042ej reads it back as data.
 */
export interface SpecReviewedEvent extends RunEventBase {
  type: EventType.SpecReviewed;
  specId: string;
  reportJson: string;
}

/**
 * 2026-10-01-7f7ae: one design_read Figma answered — the source, file and node the master read
 * and the file version and last modification the response carried.
 */
export interface DesignReadEvent extends RunEventBase {
  type: EventType.DesignRead;
  source: string;
  fileKey: string;
  nodeId: string;
  version: string;
  lastModified: string;
}

/**
 * 2026-10-13-9a59d: a spec set was published once its placement held, written or not — the
 * revision and approval the attempt works from. No revisionNumber: the publish carried no revision.
 */
export interface SpecSetPublishedEvent extends RunEventBase {
  type: EventType.SpecSetPublished;
  revisionNumber?: number | null;
  revisionCause?: string | null;
  seriesId?: string | null;
  carriedSpecIds?: string[] | null;
  approvalAt?: string | null;
  approvalConversation?: string | null;
  approvalPrincipal?: string | null;
  committed: boolean;
  /** 2026-10-13-9a59e: the cut — the set's key (the ticket key for a hand-back that never published). */
  setKey?: string | null;
  /** 2026-10-13-9a59e: the hand-back case (C# SpecHandbackCase name); null when not handed back. */
  handbackCase?: string | null;
  /** 2026-10-13-9a59e: every spec as published; empty for a hand-back. */
  specs?: SpecCutEntry[] | null;
}

/**
 * 2026-10-13-9a59f: one master pass of a spec ended — why it opened and ended (a re-engaged end names
 * its reengageReason), the verdicts it reported itself and what it left open. The ordinal is run-wide.
 */
export interface MasterPassEndedEvent extends RunEventBase {
  type: EventType.MasterPassEnded;
  specId: string;
  ordinal: number;
  passInStep: number;
  openedBecause: string;
  endedBecause: string;
  reengageReason?: string | null;
  verdictEmitted: boolean;
  criteriaMet?: number | null;
  criteriaTotal?: number | null;
  criteria?: MasterPassCriterion[] | null;
  gateLine: string;
  actionablePending: number;
  unbackedDone: number;
}

/** 2026-10-13-9a59f: the master's disposition of one criterion in one pass. Mirrors C# MasterPassCriterion. */
export interface MasterPassCriterion {
  criterion: string;
  status: string;
  evidence: string;
}

/**
 * 2026-10-13-9a59g: a hand-back was posted — the comment as the ticket received it and the ticket
 * sentence it quotes. No case: the published cut carries it.
 */
export interface SpecHandedBackEvent extends RunEventBase {
  type: EventType.SpecHandedBack;
  text: string;
  quote?: string | null;
}

/**
 * 2026-10-13-9a59g: one review of a derived cut — every review, accepted ones too. `attempt` is the
 * derivation attempt (1-based); an accepted review carries no findings.
 */
export interface SpecCutReviewedEvent extends RunEventBase {
  type: EventType.SpecCutReviewed;
  attempt: number;
  deliverable: "accepted" | "refused";
  findings: CutFinding[];
}

/** 2026-10-13-9a59g: why a spec of a cut cannot be delivered as written. Mirrors C# CutFinding. */
export interface CutFinding {
  specId: string;
  criterion: string;
  problem: string;
  why: string;
  conflictsWith?: string | null;
  cites?: string | null;
}

/**
 * 2026-10-13-8762e: one reviewer's answer in one review round of a spec (scope "spec") or of a series
 * (scope "series", specId null). `reviewer` is 0-based; the verdict is only as severe as what was
 * admitted; the evidence problems are the round's, found before any reviewer was asked.
 */
export interface SpecReviewRoundEvent extends RunEventBase {
  type: EventType.SpecReviewRound;
  specId?: string | null;
  scope: "spec" | "series";
  round: number;
  reviewer: number;
  verdict: "build" | "build-with-cuts" | "refuse";
  cuts: SpecReviewCut[];
  findings: SpecReviewFinding[];
  evidenceProblems: SpecEvidenceProblem[];
  residues: SpecReviewResidue[];
  revisionNumber?: number | null;
}

/**
 * 2026-10-13-8762o: a choice a master took by default, or (kind "memory-proposal") a feedback memory it
 * proposed — the slug as `chosen` and the file as `pointerPath`, never the body. `conversation` is the
 * design turn's conversation, null in a coding run.
 */
export interface DefaultDecisionTakenEvent extends RunEventBase {
  type: EventType.DefaultDecisionTaken;
  specId?: string | null;
  question: string;
  chosen: string;
  alternatives: string[];
  why: string;
  holdsSeries: boolean;
  kind: "decision" | "memory-proposal";
  pointerPath?: string | null;
  conversation?: string | null;
}

/** 2026-10-25-9324b: one memory a master named — the run's repository, its ledger key, and the slug. */
export interface MemoryCitation {
  repository: string;
  repoKey: string;
  slug: string;
}

/**
 * 2026-10-25-9324b: the memories a spec relied on (its whole list, replacing the one before), or one memory a
 * master disputed with its reason. A dispute outside a spec carries no spec id.
 */
export interface MemoryUseRecordedEvent extends RunEventBase {
  type: EventType.MemoryUseRecorded;
  specId?: string | null;
  project: string;
  ticketId: string;
  relied: MemoryCitation[];
  disputed?: MemoryCitation | null;
  reason?: string | null;
}

/**
 * 2026-11-10-d854c: one step a design turn reported, kept on its run. `seq` is its place in the turn, from 1;
 * `detail` is at most 500 characters.
 */
export interface DialogActivityEvent extends RunEventBase {
  type: EventType.DialogActivity;
  kind: string;
  name?: string | null;
  detail?: string | null;
  seq: number;
  turnStartedAt: string;
}

/** 2026-11-17-d6fbc: one stage a verify pass ran or skipped for one repository. Mirrors C# VerifyStageRun. */
export interface VerifyStageRun {
  stage: string;
  command: string;
  exitCode: number;
  skipped: boolean;
}

/** 2026-11-17-d6fbc: what one verify pass ran for one repository; result is passed | failed. */
export interface VerifyRepositoryPass {
  repository: string;
  result: string;
  stages: VerifyStageRun[];
}

/** 2026-11-17-d6fbc: a context whose verify block was derived from files that have moved since. */
export interface VerifyStaleDerivation {
  repository: string;
  context: string;
  files: string[];
}

/**
 * 2026-11-17-d6fbc: one verify pass (Build and test) as data, published in the verify step — `originStepIndex` names
 * the step. `result` is passed | failed.
 */
export interface VerifyPassRecordedEvent extends RunEventBase {
  type: EventType.VerifyPassRecorded;
  result: string;
  repositories: VerifyRepositoryPass[];
  staleDerivations: VerifyStaleDerivation[];
}

/** 2026-11-22-e812: the run rewrote its ticket's text from the approved specs. Mirrors C# TicketTextRewrittenEvent. */
export interface TicketTextRewrittenEvent extends RunEventBase {
  type: EventType.TicketTextRewritten;
  ticketId: string;
  description: string;
  ticketFingerprint: string;
  acceptanceCriteria?: string | null;
}

/** 2026-11-23-933db: a poc-deploy run validated a revision of a PoC. Mirrors C# PocImportedEvent. */
export interface PocImportedEvent extends RunEventBase {
  type: EventType.PocImported;
  pocId: number;
  revision: number;
  actor: string;
}

/** 2026-11-23-933dc: a holder of pocs.overrule lifted a revision's scan block; the run committed it. Mirrors C#
 *  PocOverruledEvent. */
export interface PocOverruledEvent extends RunEventBase {
  type: EventType.PocOverruled;
  pocId: number;
  revision: number;
  stage: string;
  actor: string;
  reason: string;
  findingIds: string[];
}

/** 2026-11-23-c81eb: a poc-deploy run's GitOps commit put a revision into the PoC's deploy folder (commitSha null:
 *  the folder already held it). Mirrors C# PocDeployedEvent. */
export interface PocDeployedEvent extends RunEventBase {
  type: EventType.PocDeployed;
  pocId: number;
  revision: number;
  digest: string;
  commitSha?: string | null;
  actor: string;
}

/** 2026-11-23-c81ed: a lifecycle act's GitOps commit (stop, start, rollback, apply, delete) landed (commitSha null: the
 *  folder already held it). Mirrors C# PocActedEvent. */
export interface PocActedEvent extends RunEventBase {
  type: EventType.PocActed;
  pocId: number;
  act: string;
  actor: string;
  reason?: string | null;
  revision?: number | null;
  commitSha?: string | null;
  /** 2026-11-23-c81ee: the audit act an expiry, removal or extend run records in place of the act's own. */
  auditAct?: string | null;
  /** 2026-12-01-bfd2a: where a transfer put the PoC (C# PocTransferMark); null for every other act. */
  transfer?: {
    project: string;
    repo: string;
    branch: string;
    folder: string;
    commitSha: string;
    revision: number;
    sessionId: string;
    dialogId: string;
    owner: string;
    ownerName?: string | null;
  } | null;
}

/** 2026-11-25-098f: a run pushed a head of its branch, recorded before the push. Mirrors C# BranchPushedEvent. */
export interface BranchPushedEvent extends RunEventBase {
  type: EventType.BranchPushed;
  branch: string;
  sha: string;
}

/** 2026-12-03-2ab4d: a theme-read run drafted a theme DESIGN.md from screenshots; problems are what the theme rule still
 *  names after the one retry, empty when it passes. Nothing is saved. Mirrors C# ThemeDraftReadEvent. */
export interface ThemeDraftReadEvent extends RunEventBase {
  type: EventType.ThemeDraftRead;
  designMd: string;
  problems: string[];
}

/** 2026-11-18-3863f: a deploy delivered — its pull request, or the pipeline run it started (null id: the host did
 *  not name it). Mirrors C# DeployDeliveredEvent. */
export interface DeployDeliveredEvent extends RunEventBase {
  type: EventType.DeployDelivered;
  project: string;
  context: string;
  contextRepo?: string | null;
  environment: string;
  version: string;
  delivery: string;
  repo: string;
  url: string;
  pullRequestUrl?: string | null;
  pipelineRunId?: string | null;
  /** 2026-11-18-3863h: environments deployed once this one settles green. */
  promotesTo?: string[] | null;
}

/** 2026-10-13-8762e: one cut a reviewer named; evidence is "repo/path:line [Aid]". Mirrors C# SpecReviewCut. */
export interface SpecReviewCut {
  register: string;
  quote: string;
  replacement?: string | null;
  evidence: string;
  specId?: string | null;
}

/** 2026-10-13-8762e: one admitted finding with the look it rests on. Mirrors C# SpecReviewFinding. */
export interface SpecReviewFinding {
  text: string;
  evidence: string;
  /** 2026-11-13-b3a2: the question only the owner can answer, when the objection is the owner's decision. */
  decision?: string | null;
}

/** 2026-10-13-8762e: a fact whose cited evidence does not resolve. Mirrors C# SpecEvidenceProblem. */
export interface SpecEvidenceProblem {
  claim: string;
  problem: string;
}

/** 2026-10-13-8762e: replaced wording still standing in another register. Mirrors C# SpecReviewResidue. */
export interface SpecReviewResidue {
  register: string;
  quote: string;
}

/** 2026-10-13-9a59e: one spec of a published cut. Mirrors C# SpecCutEntry; its text is the branch's (2026-11-17-a0b6b). */
export interface SpecCutEntry {
  specId: string;
  ordinal: number;
  fileStem: string;
  goal: string;
  repos: string[];
}

export type RunEvent =
  | RunStartedEvent
  | RunFinishedEvent
  | SandboxCreatedEvent
  | SandboxDisposedEvent
  | StepStartedEvent
  | StepFinishedEvent
  | DecisionLoggedEvent
  | GateCheckedEvent
  | TriageRouteEvent
  | LlmCallStartedEvent
  | LlmCallFinishedEvent
  | SandboxCommandEvent
  | SandboxOutputEvent
  | SandboxResultEvent
  | ToolCallEvent
  | ToolResultEvent
  | L1StepDetailEvent
  | TicketFetchedEvent
  | CatalogLoadedEvent
  | CatalogIssueEvent
  | PullRequestOutcomeEvent
  | TicketInstructionIgnoredEvent
  | SubAgentSpawnedEvent
  | SubAgentObservationEvent
  | SubAgentFindingEvent
  | SubAgentFileWrittenEvent
  | SubAgentToolCallEvent
  | SubAgentCompletedEvent
  | SubAgentMessagedEvent
  | RunCancelRequestedEvent
  | SandboxVanishedEvent
  | RunCheckpointedEvent
  | ExpectationRatifiedEvent
  | RunStoryRecordedEvent
  | RunBudgetResolvedEvent
  | LedgerTransitionsRecordedEvent
  | PipelineStepsPlannedEvent
  | RunWorkShapeResolvedEvent
  | SpecStateChangedEvent
  | SpecRecordedEvent
  | SpecReviewedEvent
  | DesignReadEvent
  | SpecSetPublishedEvent
  | MasterPassEndedEvent
  | SpecHandedBackEvent
  | SpecCutReviewedEvent
  | SpecReviewRoundEvent
  | DefaultDecisionTakenEvent
  | MemoryUseRecordedEvent
  | DialogActivityEvent
  | VerifyPassRecordedEvent
  | DeployDeliveredEvent
  | TicketTextRewrittenEvent
  | PocImportedEvent
  | PocOverruledEvent
  | PocDeployedEvent
  | PocActedEvent
  | BranchPushedEvent
  | ThemeDraftReadEvent;

/** p0327: the pending question of a status="waiting_for_input" run, joined
 *  from its checkpoint row at query time (REST detail only). */
export interface PendingQuestionInfo {
  questionId: string;
  type: string;
  text: string;
  context: string | null;
  choices: string[];
  defaultAnswer: string | null;
  askedAt: string;
  answerDeadlineAt: string;
  /** 2026-11-27-3532e: the series whose master holds the question, on the run's own read; absent where a person answers. */
  seriesId?: string | null;
  /** 2026-11-30-9f35d: the project secret the question asks for — answered by storing it on the card. */
  secretName?: string | null;
  /** 2026-11-30-9f35d: the run's project, where such a value is stored. */
  project?: string | null;
}

/** p0344b: server-computed state of one story beat. Derived from the typed
 *  pipeline commands on the backend — never guessed from step labels. */
export type BeatState = "done" | "active" | "pending" | "failed" | "skipped";

/** p0344b: the five story beats, each with its server-computed state. */
export interface RunBeats {
  ticket: BeatState;
  plan: BeatState;
  building: BeatState;
  verify: BeatState;
  outcome: BeatState;
}

/** p0344b: one persisted progress-ledger row (p0341), served on the detail. */
export interface ProgressLedgerEntry {
  id: string;
  activity: string;
  status: "pending" | "in_progress" | "done";
  target: string | null;
}

/** p0344b: one acceptance criterion with its keystone disposition. */
export interface AcceptanceCriterion {
  text: string;
  status: "met" | "unmet" | "not_applicable" | "unproven";
  reason: string | null;
  /** 2026-08-25-7f5a: what the disposition was decided on — a path in the delivery, a
   *  command that ran, or a pattern the account searched for. Absent on runs written
   *  before the account reached this page. */
  citation?: string | null;
}

/** p0344b: the run's persisted acceptance dispositions (p0340 keystone). */
export interface RunAcceptance {
  criteria: AcceptanceCriterion[];
  outcome: string | null;
  ratifiedBy: string | null;
  /** 2026-08-25-7f5a: which judge decided these. `delivery_account` is the independent
   *  read of the branch the gate refuses a run on; `master_verification` is the agent's
   *  own report of its own work. Absent on every run written before the distinction
   *  existed. */
  source?: "delivery_account" | "master_verification" | null;
  /** 2026-09-06-3d81: the criteria the agent declined — ones no work in this repository
   *  could make true — with the evaluated meaning of not doing each. Beside the rows, not
   *  among them: the rows are what the gate decided on. Absent on earlier runs. */
  declined?: DeclinedCriterion[] | null;
  /** 2026-10-12-6bfad: accounts nobody could take — a red build, a diff that would not run —
   *  with why. Not criteria and never counted as one. Absent on runs served before. */
  unmeasured?: UnmeasuredAccount[] | null;
  /** 2026-11-18-c8e2d: what the masters fixed beyond their specs' lines. Absent on runs before the master's report
   *  was the account — which is how the page tells the two apart. */
  fixedInPassing?: string[] | null;
  /** 2026-11-18-c8e2d: the follow-up specs the masters proposed, each with the spec it came from. */
  followUps?: FollowUp[] | null;
  /** 2026-11-18-98fa: each spec master's markdown report, shown as written and never parsed. Present on runs whose
   *  masters wrote a report — they carry no criterion rows. */
  reports?: MasterReport[] | null;
}

/** 2026-11-18-98fa: one spec master's report — markdown, rendered as written. */
export interface MasterReport {
  markdown: string;
  specId?: string | null;
}

/** 2026-11-18-c8e2d: a follow-up spec a master proposed instead of holding its spec for it. */
export interface FollowUp {
  goal: string;
  why: string;
  specId?: string | null;
}

/** 2026-10-12-6bfad: one account that judged no criterion. `repositories` is one repository
 *  key, or the comma-joined keys a spec-wide account spans. */
export interface UnmeasuredAccount {
  repositories: string;
  reason: string | null;
}

/** 2026-09-06-3d81: one declined criterion and the agent's evaluated reason. */
export interface DeclinedCriterion {
  text: string;
  reason: string;
  spec?: string | null;
}

/**
 * p0404: where wall-clock went, for a step or a whole run. Model and sandbox are
 * measured; scaffolding is the remainder the server subtracts. `throttleMs` is a
 * SUBSET of `modelMs`, so the sum that reconstructs the duration is
 * model + sandbox + scaffolding. `scaffoldingMs` is null while the duration it is
 * subtracted from is unknown — a step still running.
 */
export interface RunTimeSplit {
  modelMs: number;
  throttleMs: number;
  sandboxMs: number;
  scaffoldingMs: number | null;
}

export interface RunSnapshot {
  runId: string;
  pipeline: string;
  trigger: string;
  /** 2026-08-25-39ab: OPTIONAL because the server is entitled to answer without
   *  them — a row a projector has not filled yet, a payload from a build that
   *  does not carry them. They were declared required and dereferenced anyway
   *  (`repos.length`, `status.toLowerCase()`), which is how one absent field
   *  blanked the whole document. Consumers read them as absent. */
  repos?: string[] | null;
  status?: string | null;
  prUrl: string | null;
  summary: string | null;
  startedAt: string;
  finishedAt: string | null;
  sandboxes: number;
  stepIndex: number;
  stepName: string | null;
  totalSteps: number;
  lastEventType: string | null;
  /** p0175-fix: rolled-up LLM cost from LlmCallFinished events. */
  costUsd: number;
  llmCalls: number;
  /**
   * p0363: wall-time decomposition. Total LLM call time (incl. throttle) and
   * how much of it was client-side rate-limiter waiting for TPM/RPM budget.
   * Optional: servers older than p0363 don't emit them.
   */
  llmDurationMs?: number;
  throttleWaitMs?: number;
  /** p0404: the run's four-way wall-clock split, rolled up from the per-step
   *  attribution the server persists. Detail-only; absent on the list and live
   *  SignalR paths and on runs whose steps carry no attributed time. */
  timeSplit?: RunTimeSplit | null;
  /** p0184: ticket id + human-readable title surfaced by TicketFetchedEvent.
   *  Null until the FetchTicket step lands on the stream. */
  ticketId: string | null;
  ticketTitle: string | null;
  /** p0186: agent display label ("type/model"). Null for pre-p0186 runs. */
  agentName: string | null;
  /** p0200: flipped true by RunCancelRequestedEvent. RunCard renders
   *  "cancelling…" until the terminal RunFinished lands. */
  cancelRequested: boolean;
  /** p0320d: 1-based FIFO position for a status="queued" run, computed at query
   *  time from the capacity queue. Absent/null for non-queued runs and on the
   *  live SignalR path. */
  queuePosition?: number | null;
  /** p0332: RESERVED capacity-time for a finished run — memory request × pod
   *  lifetime in Gi·minutes, summed over sandboxes (and a legacy run's spawned orchestrator).
   *  Reservation, NOT measured consumption and NOT money. Null while running,
   *  on pre-p0332 rows, and on the live SignalR path. */
  reservedGiMinutes?: number | null;
  /** p0327: the parked run's pending DialogQuestion for status
   *  "waiting_for_input". Present on the REST detail path only. */
  pendingQuestion?: PendingQuestionInfo | null;
  /** p0336: the run's capacity calculation — pods (each with its resolved limit),
   *  totals, dropped repos/contexts, the human reason, and whether the run holds
   *  a budget reservation. Joined from the ledger on the REST path. */
  footprint?: RunFootprintView | null;
  /** p0348: the pods the run ACTUALLY spawned (from the persisted RunSandbox
   *  rows) — the honest "live compute" the side rail shows, distinct from the
   *  over-counting reservation in `footprint`. Null/absent until the first
   *  sandbox lands (client renders "calculating…") and on the live SignalR path.
   *  Persists after the run because the rows do. */
  liveCompute?: RunComputeView | null;
  /** p0344b: server-computed beat states (list + detail). Null/absent on runs
   *  persisted before the beats existed — the client renders NO storybar then,
   *  never a guess. */
  beats?: RunBeats | null;
  /** p0344b: the persisted p0341 progress ledger (detail only). Null/absent on
   *  pre-migration rows. */
  progressLedger?: ProgressLedgerEntry[] | null;
  /** p0344b: persisted per-criterion acceptance dispositions (detail only).
   *  Null/absent on pre-migration rows — the client falls back to the
   *  ExpectationRatified event, or an honest empty state. */
  acceptance?: RunAcceptance | null;
  /** p0350: EVERY pull request the run opened (one per repo). `prUrl` above is
   *  the first opened PR for back-compat; this carries all of them so a
   *  multi-repo run shows each. Empty/absent when no PR was opened. */
  pullRequests?: RunPullRequest[] | null;
  /** p0357: the resolved cost budget (complexity tier + cap from ScopeRepos).
   *  `costUsd` renders against `budgetCapUsd` as a spent/cap bar. Absent before
   *  ScopeRepos lands, on Unknown-tier runs, and on pre-p0357 rows. */
  budgetTier?: string | null;
  budgetCapUsd?: number | null;
  budgetCapTokens?: number | null;
  /** p0413: the SHAPE the scope classifier stated for this ticket
   *  (deterministic / judgement / mixed) and the one line that says why — the
   *  signal that decided how the ticket was cut into specs. Absent when no
   *  shape was stated and on pre-p0413 rows. */
  workShape?: string | null;
  workShapeReason?: string | null;
  /** 2026-10-13-9a59a: the run row's project and tracker platform (REST paths only). */
  project?: string | null;
  platform?: string | null;
  /** 2026-11-29-c7c2f: who cancelled the run (a personal token's label included), beside the reason code. Absent when
   *  nobody did and on older rows. */
  cancelledBy?: string | null;
  /** 2026-11-24-35ff: true when the server started the run itself (a series beat, a landing's follow-up, a sweep), from
   *  the pipeline's declared origin. The runs list hides these unless the viewer asks. Absent on older servers. */
  system?: boolean;
}

/** p0350: one pull request a run opened, per repo. */
export interface RunPullRequest {
  repo: string;
  url: string;
  status: string;
  isDraft: boolean;
}

/** p0347: the status of one per-repo pull-request attempt the agent recorded at
 *  open time. "opened" = a PR exists (url set); "no_changes" = the run produced
 *  nothing to open; "failed" = the open itself failed (reason set).
 *  p0490 adds the two outcomes of finishing one: "completed" = the run merged the PR
 *  it opened; "completion_refused" = the platform declined (branch policy, required
 *  reviewer, required build) and the PR is STILL OPEN, with the reason set.
 *  p0501 adds "completion_armed" = the platform accepted the instruction and will merge
 *  the PR ITSELF once its policy passes — nobody has to come back to it. Mirrors
 *  the C# PullRequestStatuses vocabulary. */
export type PullRequestStatus =
  | "opened"
  | "no_changes"
  | "failed"
  | "completed"
  | "completion_armed"
  | "completion_refused"
  /** 2026-11-17-3435b: the run's gate passed; the pull request waits for the host's CI (review: none). */
  | "awaiting_ci"
  /** 2026-11-24-6811c: a refresh-base run left the branch unchanged; the PR is still open and the reason says why. */
  | "refresh_refused";

/** p0347: one row of GET /api/pull-requests — a per-repo PR outcome flattened
 *  across runs and joined with its run/ticket facts, newest-first. */
export interface PullRequest {
  runId: string;
  ticketId: string | null;
  ticketTitle: string | null;
  pipeline: string;
  repo: string;
  status: PullRequestStatus;
  url: string | null;
  reason: string | null;
  openedAt: string;
}

/** p0336: one pod in a run's computed footprint. */
export interface RunFootprintPod {
  repo: string;
  contexts: string[];
  image: string;
  cpuLimit: string;
  memLimit: string;
}

/** p0336: a repo/context scoping dropped from the footprint, with why. */
export interface DroppedContext {
  repo: string;
  context: string | null;
  reason: string;
}

/** p0336: the run's capacity calculation for the footprint panel. */
export interface RunFootprintView {
  /** 2026-08-25-39ab: optional — a reservation the server answers without its
   *  pod list is a reservation with no pods to draw, not a crash. */
  pods?: RunFootprintPod[] | null;
  totalCpuLimit: string;
  totalMemLimit: string;
  dropped: DroppedContext[];
  reason: string;
  reserved: boolean;
}

/** p0348: one pod the run actually spawned (a persisted RunSandbox row).
 *  2026-10-13-9a59i: how it ended replaces the old status — endReason is one of exited,
 *  oom-killed, vanished, gone, released-at-park, released-at-requeue, released-at-end,
 *  unobserved (released while the run is still going); null while open or on older rows. */
export interface RunComputePod {
  repo: string;
  image: string;
  mem: string;
  endReason: string | null;
  exitCode: number | null;
  oomKilled: boolean | null;
}

/** p0348: the pods a run actually spawned — the honest live-compute view. */
export interface RunComputeView {
  /** 2026-08-25-39ab: optional for the same reason as the footprint's — the rail
   *  used to assert both of these non-null three times over. */
  pods?: RunComputePod[] | null;
  totalMem?: string | null;
}

export interface OverviewSnapshot {
  active: RunSnapshot[];
  recent: RunSnapshot[];
  /**
   * p0175-fix: server-computed 24h rollup. Null when the snapshot was
   * produced before the field existed (defensive — should always be
   * present from a current backend).
   */
  systemActivity: SystemActivitySnapshot | null;
}

/**
 * p0175-fix: server-truth 24h KPI rollup pushed alongside the overview
 * snapshot + live via SystemActivityUpdated. Replaces the
 * client-derived useActivityKpis + useChannelBreakdown which drifted
 * once the 500-event client buffer overflowed.
 */
export interface SystemActivitySnapshot {
  ticketsScanned: number;
  ticketsTriggered: number;
  ticketsSkipped: number;
  webhooksReceived: number;
  webhooksActioned: number;
  pollCyclesStarted: number;
  pollCyclesFinished: number;
  eventsPerSource: Record<string, number>;
}

// p0367/p0370: the coalesced sandbox-activity beat that replaced the per-tool-call
// firehose on the Run group — at most one per run per throttle interval. Carries
// the running command count + the latest command so the detail view still shows
// life without the O(tool-calls) flood. Server contract: SandboxActivityRollup.
export interface SandboxActivityRollup {
  runId: string;
  repo: string;
  commands: number;
  lastCommand: string | null;
  lastSummary: string | null;
  timestamp: string;
}

import type { EndDetail, PendingQuestionInfo, SpecEvidenceProblem, SpecReviewResidue } from "@/types/hub-events";
import type { SpecDialogOpenQuestion, SpecDialogProposalFinding, SpecDialogReviewRound, SpecDialogSpend } from "@/types/spec-dialog";

// 2026-10-13-9a59p: the ticket list as GET /api/tickets serves it (TicketListView and the records
// under it in AgentSmith.Server/Models, camelCase). Fields a later member of the series added are
// optional: an older server omits them, and the list draws nothing rather than a guess.

/** The server's buckets, exactly as TicketBucket spells them. 2026-11-23-d60d: no in-review bucket — an open pull request
 *  that can merge or whose CI is red is needs_you, one that waits is working. */
export type TicketServerBucket =
  | "needs_you"
  | "working"
  | "stuck"
  | "idle"
  | "done"
  /** 2026-10-14-dbcen: filed, no run on record, a ticket it requires has not landed */
  | "blocked"
  /** 2026-10-14-dbcen: filed, no run on record, nothing it requires is open */
  | "filed"
  /** 2026-10-15-114fd: a person closed it here (kind by-hand) or on its tracker (kind tracker) */
  | "closed"
  /** 2026-10-15-114fd: the last attempt failed */
  | "failed"
  /** 2026-10-15-114fd: every pull request was closed without a merge */
  | "pr_closed";

/** The buckets as the URL spells them (?bucket=), in the order the list shows them. */
export const TICKET_BUCKETS = [
  "needs-you", "working", "stuck", "blocked", "filed", "pr-closed", "failed", "ended", "done", "closed",
] as const;
export type TicketBucket = (typeof TICKET_BUCKETS)[number];

/** URL bucket -> the server's word. "ended" is the server's idle: an attempt that ended neither failed, cancelled nor delivered (2026-11-17-f9b0a). */
export const SERVER_BUCKET: Readonly<Record<TicketBucket, TicketServerBucket>> = {
  "needs-you": "needs_you",
  working: "working",
  stuck: "stuck",
  blocked: "blocked",
  filed: "filed",
  "pr-closed": "pr_closed",
  failed: "failed",
  ended: "idle",
  done: "done",
  closed: "closed",
};

/** One attempt as the row marks it, oldest first. */
export interface TicketAttemptMark {
  runId: string;
  status: string;
  endedOnInfrastructure: boolean;
  handedBack: boolean;
  /** 2026-11-22-50d7a: why the attempt began; absent or null where the list did not read its record */
  cause?: AttemptCause | null;
  /** 2026-11-22-50d7a: why its run ended (RUN_END_KINDS); null when unclassified */
  endKind?: string | null;
}

/** One pull request of a ticket, as its review record says. */
export interface TicketPullRequest {
  number: string;
  url: string;
  repo: string;
  /** open | merged | closed | unsupported | unread */
  state: string;
  /** none | approved | changes-requested | changes-requested-untrusted | rejected */
  decision: string;
  by: string | null;
  lastActivityAt: string | null;
  stateAt: string | null;
  note: string | null;
  /** 2026-11-17-3435a: the CI the newest read saw on the head; absent or null before a CI read. */
  ci?: TicketPullRequestCi | null;
  /** 2026-11-24-f9c5f: the branch it targets as its record read it; absent or null before a read. */
  target?: string | null;
}

/** 2026-11-17-3435a: one failed CI check — its name, the link to its full log, a bounded excerpt. */
export interface TicketCiFailure {
  name: string;
  url: string | null;
  excerpt: string;
}

export interface TicketPullRequestCi {
  /** none | pending | green | red */
  state: string;
  headSha: string | null;
  at: string | null;
  failures: TicketCiFailure[];
}

export interface AttemptSource {
  kind: string;
  url?: string | null;
  id?: string | null;
  detail?: string | null;
}

/** Why the newest attempt with a record began (AttemptChannels). */
export interface AttemptCause {
  channel: string;
  actor?: string | null;
  at?: string | null;
  source?: AttemptSource | null;
}

/** done | carried | live | asked | failed | handed_back | superseded | not_started */
export type TicketSeriesCellState = string;

export interface TicketSeriesStrip {
  /** cut | deriving | handed_back | none */
  derive: string;
  cells: Array<{ specId: string; state: TicketSeriesCellState }>;
}

/** A needs-you question row's question and the run that asks it. */
export interface TicketPendingQuestion {
  runId: string;
  question: PendingQuestionInfo;
}

export interface TicketSummary {
  project: string;
  ticketId: string;
  ticketKey: string | null;
  platform: string | null;
  title: string | null;
  bucket: TicketServerBucket;
  /** question | handback on a needs-you row; by-hand | tracker on a closed row */
  kind: string | null;
  since: string | null;
  attemptCount: number;
  cost: number;
  newestRunId: string;
  status: string;
  lastOutcome: string | null;
  queuePlace: number | null;
  pendingQuestion: TicketPendingQuestion | null;
  specsDone: number;
  specsTotal: number;
  attempts: TicketAttemptMark[];
  pullRequests?: TicketPullRequest[];
  cause?: AttemptCause | null;
  trackerState?: string | null;
  webUrl?: string | null;
  seriesStrip?: TicketSeriesStrip | null;
  unchangedSinceLastAttempt?: boolean | null;
  checkedAt?: string | null;
  handback?: { text: string; at: string } | null;
  /** merged | unmerged once every pull request ended; null while any is open or unread */
  landing?: string | null;
  /** 2026-10-14-dbcen: a never-run ticket's unlanded requirements; null on a run-bearing row */
  waitsFor?: TicketWaitsFor[] | null;
  /** 2026-10-14-dbcen: a never-run ticket filed as a ticket text (its run derives its specs); null on a run-bearing row */
  ticketText?: boolean | null;
  /** 2026-10-15-114fd: the stored close mark, in force or not — drawn only while the bucket is closed */
  closed?: TicketClosed | null;
  /** 2026-11-23-31dcg: what holds the ticket and who moves it, read on the server; null when nothing holds it */
  hold?: TicketHold | null;
}

/** 2026-11-23-31dcg: who moves a held ticket — admin > decide > plan > merge > nobody when several apply (TicketHoldAddressees). */
export type TicketHoldAddressee = "admin" | "decide" | "plan" | "merge" | "nobody";

/** 2026-11-23-31dcg: the case a hold was read from; it names the hold's sentence (TicketHoldCases). */
export type TicketHoldCase =
  | "image_untrusted" | "bootstrap_missing" | "preflight"
  | "question" | "question_plan" | "question_environment" | "handback" | "readiness_unknown" | "infrastructure" | "interrupted" | "criteria_unmet" | "failed" | "shortfall"
  | "text_edited"
  | "merge_next" | "starts_on_merge"
  /** 2026-11-27-e451: the series' next merge is its master's (review none, or end into the series branch) — nobody's */
  | "merging"
  /** 2026-11-27-e451: a led ticket's conflict to refresh, or draft to publish — the series master's step, nobody's */
  | "master_refresh" | "master_draft"
  /** 2026-11-23-d60d: an open pull request that can merge now, red CI on one, and CI still running on one */
  | "merge_ready" | "ci_failed" | "ci_running"
  /** 2026-11-23-0219: a required build that has not started on an open pull request's head */
  | "ci_not_started"
  /** 2026-11-24-6811a: the host says an open pull request conflicts with its base */
  | "pr_conflict"
  /** 2026-11-24-6811d: a refresh-base run brings its pull request up to date; or it left the branch unchanged (detail: why) */
  | "refreshing" | "refresh_refused"
  /** 2026-11-26-5201f: the host still needs a person's approval on an open pull request — a person's step, not CI */
  | "approval_needed"
  /** 2026-11-26-5201f: an open pull request is still a draft — the host asks nobody to approve it */
  | "pr_draft"
  | "working" | "model_wait" | "queued" | "resuming" | "restarting" | "merge_after" | "retarget" | "prerequisite"
  /** 2026-11-27-ecf2e: the series master was refused starting it — its approver may not start runs; a person starts it */
  | "start_refused";

/** 2026-11-23-31dcg: the one act of a hold; the target is a run id (retry), a series id (merge, series), a path
 *  (settings) or the project (init) (TicketHoldActs). 2026-11-23-31dch: a conversation with a series id is that series'.
 *  2026-11-23-d60d: pull_request opens the one open pull request (its URL; null when several are open).
 *  2026-11-23-849e: series opens the series' page (it replaced merge_next, which offered a merge nobody could make). */
export interface TicketHoldAct {
  kind: "answer" | "conversation" | "retry" | "merge" | "series" | "settings" | "init" | "pull_request";
  target: string | null;
}

/** 2026-11-23-31dcg: one ticket's hold (TicketHold). */
export interface TicketHold {
  addressee: TicketHoldAddressee;
  case: TicketHoldCase;
  act: TicketHoldAct | null;
  since: string | null;
  /** The attempt the sentence names, from 1. */
  attempt: number | null;
  /** The tickets the sentence names. */
  names: string[];
  /** What a stop recorded about its cause, quoted by the sentence; null otherwise. */
  detail?: EndDetail | null;
  /** 2026-11-23-31dci: a wait on nobody that outlasted the configured minutes and is the admin's now (TicketHoldEscalation). */
  escalation?: TicketHoldEscalation | null;
  /** 2026-11-23-849e: the series' merge after this one (merge_next) or the merge that comes first (starts_on_merge). */
  next?: string | null;
  /** 2026-11-23-849e: how many merges a starts_on_merge hold waits for. */
  merges?: number | null;
}

/** 2026-11-23-31dci: why a wait is the admin's — it lasted longer than afterMinutes, the value of the config key `key`. */
export interface TicketHoldEscalation {
  afterMinutes: number;
  key: string;
}

/** 2026-11-23-31dci: one ticket an admin's hold lies on, as System → Needs attention lists it (AdminHoldView). */
export interface AdminHoldItem {
  project: string;
  ticketId: string;
  ticketKey: string | null;
  title: string | null;
  since: string | null;
  hold: TicketHold;
}

/** 2026-11-23-31dci: every admin hold across the projects the admin sees, the longest held first (AdminHoldsView). */
export interface AdminHolds {
  holds: AdminHoldItem[];
}

/** 2026-10-15-114fd: a person's close of a ticket as the server stored it (TicketClosedView). */
export interface TicketClosed {
  at: string;
  by: string;
  note: string | null;
  closedPullRequests: string[];
  trackerClosed: boolean;
}

/** 2026-10-15-114fd: why a closed row is closed (TicketClosedKinds). */
export const TICKET_CLOSED_BY_HAND = "by-hand";
export const TICKET_CLOSED_TRACKER = "tracker";

/** 2026-10-14-dbcen: a ticket a never-run ticket waits for, named by its tracker key. */
export interface TicketWaitsFor {
  ticketId: string;
  project: string | null;
  key: string;
  title: string;
  /** 2026-10-15-114fd: the required ticket is closed; this one still waits */
  closed?: boolean;
  /** 2026-11-22-6d85d: its merge is one of those that unblock this ticket — every prerequisite is green */
  startsOnMerge?: boolean;
}

export interface TicketCounts {
  needsYou: number;
  working: number;
  running: number;
  queued: number;
  idle: number;
  oldestNeedsYouSince: string | null;
  monthCost: number;
  truncated: boolean;
  done: number;
  openPullRequests: number;
  doneThisMonth: { tickets: number; attempts: number };
  lastDone: { project: string; ticketId: string; at: string } | null;
  stuck: number;
  /** 2026-10-14-dbcen */
  blocked?: number;
  filed?: number;
  /** 2026-10-15-114fd */
  closed?: number;
  failed?: number;
  prClosed?: number;
  /** 2026-11-23-31dcg: the tickets an admin's hold lies on — Your move adds them for an admin */
  adminHolds?: number;
}

export interface TicketListView {
  tickets: TicketSummary[];
  nextCursor: string | null;
  counts: TicketCounts;
}

// 2026-10-13-9a59q: the ticket page's reads — GET /api/tickets/{project}/{ticketId} (TicketDetailView),
// .../series[?runId=] (TicketSeriesView), .../conversation (TicketConversationView) and
// GET /api/runs/{runId}/passes (RunPassesView), camelCase as AgentSmith.Server/Models serves them.

/** A per-repository pull-request outcome as the run row recorded it (opened | no_changes | failed). */
export interface TicketRunPullRequest {
  repo: string;
  status: string;
  url: string | null;
  reason: string | null;
  openedAt: string;
}

/** A spec the attempt executed (a RunSpec row, not_started included). */
export interface TicketExecutedSpec {
  specId: string;
  ordinal: number;
  title: string;
  status: string;
  verdict: string | null;
}

export interface TicketAttemptRevision {
  number: number;
  cause: string | null;
  seriesId: string | null;
  carriedIds: string[];
  approvalAt: string | null;
}

/** One attempt at the ticket, numbered from 1 by run id. */
export interface TicketAttempt {
  number: number;
  runId: string;
  status: string;
  startedAt: string;
  finishedAt: string | null;
  cost: number;
  endedOnInfrastructure: boolean;
  handedBack: boolean;
  pullRequests: TicketRunPullRequest[];
  executedSpecs: TicketExecutedSpec[];
  pendingQuestion: PendingQuestionInfo | null;
  cause?: AttemptCause | null;
  revision?: TicketAttemptRevision | null;
  /** 2026-10-16-86e6a: the run's own end text, verbatim; null while it has none */
  summary?: string | null;
  /** 2026-10-16-86e6a: why it ended, as its producer recorded it (RUN_END_KINDS); null when unclassified */
  endKind?: string | null;
  /** 2026-11-16-f3fba: the refusal's subject and the setting that lifts it; null when the end named none */
  endDetail?: EndDetail | null;
}

/** 2026-10-16-86e6a: the server's RunEndKinds, as the attempt's endKind spells them. */
export const RUN_END_KINDS = {
  imageUntrusted: "image-untrusted",
  preflight: "preflight",
  bootstrapMissing: "bootstrap-missing",
  criteriaUnmet: "criteria-unmet",
  superseded: "superseded",
  readinessUnknown: "readiness-unknown",
  /** 2026-11-19-1b72a: a queued start dropped because its series is paused; resume starts it again. */
  seriesPaused: "series-paused",
} as const;

export interface TicketOtherRun {
  runId: string;
  pipeline: string;
  status: string;
  startedAt: string;
  finishedAt: string | null;
  cost: number;
  neverStarted: boolean;
}

export interface TicketActedSince {
  kind: string;
  who: string | null;
  at: string;
  url?: string | null;
}

/** 2026-10-26-bdd0f: what came of a spec derivation. */
export type TicketDerivationOutcome = "running" | "derived" | "asked" | "not-finished";

/** 2026-10-26-bdd0f: one spec derivation of the ticket — not an attempt. summary is the run's own sentence. */
export interface TicketDerivation {
  runId: string;
  status: string;
  startedAt: string;
  finishedAt: string | null;
  cost: number;
  outcome: TicketDerivationOutcome;
  specCount: number;
  pullRequests: string[];
  summary: string | null;
}

export interface TicketDetail {
  summary: TicketSummary;
  branch: string;
  attempts: TicketAttempt[];
  otherRuns: TicketOtherRun[];
  actedSince?: TicketActedSince[] | null;
  derivations?: TicketDerivation[] | null;
  /** 2026-11-23-31dcc: the newest series run holding the ticket, ended ones included; null outside any. */
  seriesRun?: { id: string; name: string } | null;
}

export interface TicketSpecStep {
  id: string;
  action: string;
  target: string | null;
}

export interface TicketSeriesCriterion {
  text: string;
  /** met | unmet | not_applicable | unproven; null while unjudged */
  verdict: string | null;
  note: string | null;
  citation: string | null;
  overrule: { humanStatus: string; reason: string; author: string; at: string } | null;
}

export interface TicketSeriesStepWorked {
  stepId: string;
  state: string | null;
  doneByRunId: string | null;
  doneByAttempt: number | null;
  doneInPass: number | null;
}

export interface TicketSeriesSpec {
  specId: string;
  ordinal: number;
  /** Null for a spec read from the run record: no cut named its file. */
  fileStem: string | null;
  goal: string;
  repos: string[];
  steps: TicketSpecStep[];
  yaml: string;
  /** not_started | in_progress | done | failed | handed_back | superseded | carried */
  state: string;
  executedBy: string | null;
  executedByAttempt: number | null;
  done: TicketSeriesCriterion[];
  unmeasured: Array<{ repositories: string; reason: string | null }>;
  worked?: TicketSeriesStepWorked[] | null;
  /** 2026-10-13-8762m: the executing attempt's record's build note; null when there is no record. */
  buildNote?: TicketSeriesBuildNote | null;
  /** False when only the goal was recorded; recordNote says why. */
  hasRecord?: boolean;
  /** "no record" | "record unreadable"; null with a record. */
  recordNote?: string | null;
  /** False for a terminal spec none of whose criteria carries a verdict. */
  verdictRecorded?: boolean;
  /** 2026-10-16-86e6e: the run whose acceptance gave the verdicts and whose judgements are read; null when none did. */
  judgedBy?: string | null;
  /** 2026-11-18-c8e2d: the follow-up specs that attempt's master proposed; absent on runs before the master's report. */
  followUps?: TicketSeriesFollowUp[] | null;
  /** 2026-11-18-98fa: that attempt's master's markdown report, shown as written; absent before. */
  report?: string | null;
}

/** 2026-11-18-c8e2d: a follow-up a spec's master proposed, filed by its run, spec and place. */
export interface TicketSeriesFollowUp {
  goal: string;
  why: string;
  runId: string;
  index: number;
}

/** 2026-10-13-8762m: what a spec's master handed forward; `missing` when it left no note. */
export interface TicketSeriesBuildNote {
  missing: boolean;
  renamed: string[];
  moved: string[];
  persisted: string[];
  deviations: string[];
}

/** Run acceptance a run-record read could not tie to one spec. */
export interface TicketSeriesUnattributed {
  runId: string;
  attempt: number;
  criteria: TicketSeriesCriterion[];
  unmeasured: Array<{ repositories: string; reason: string | null }>;
}

export interface TicketSeries {
  project: string;
  ticketId: string;
  /** The attempt the cut came from; null when no attempt published one. */
  runId: string | null;
  attempt: number | null;
  at: string | null;
  setKey: string | null;
  handback: { case: string; runId: string; attempt: number; at: string } | null;
  /** passed | failed | skipped */
  gate: { status: string; specCount: number; runId: string } | null;
  specs: TicketSeriesSpec[];
  revisions: Array<{ number: number; cause: string | null; runId: string; attempt: number; at: string | null }>;
  recorded: boolean;
  /** cut | run-record | branch — run-record when the attempts predate the cut and the specs come from their rows;
   *  branch when no attempt published a cut and the specs are the set the ticket branch holds. */
  source?: string;
  /** 2026-11-17-a0b6b: why the ticket's spec set could not be read; null when it was. 2026-11-28-db88a: the set is stored for
   *  the ticket; only one from before that is read off its branch. */
  branchUnread?: string | null;
  unattributedCriteria?: TicketSeriesUnattributed[] | null;
  /** The series runway on the default read; null for a one-chunk ticket or a per-attempt read. */
  budget?: TicketSeriesBudget | null;
}

/** start | hold | complete */
export type SeriesNext = string;

/** off | misconfigured | handed-back | cancelled | incomplete | no-progress | budget-usd | wall-clock |
 *  default-pending | refused | closed */
export type SeriesHeldReason = string;

/** Spend and summed run time of the chain of attempts against the series caps, and whether the next starts. */
export interface TicketSeriesBudget {
  spentUsd: number;
  capUsd: number;
  elapsedHours: number;
  capHours: number;
  /** The chain's first attempt number. */
  chainFrom: number;
  next: SeriesNext;
  heldBecause: SeriesHeldReason | null;
}

export interface RunPassCost {
  costUsd: number;
  calls: number;
}

export interface RunPassCriterion {
  criterion: string;
  /** met | not_applicable | unmet */
  status: string;
  evidence: string;
}

export interface RunPassStepMoved {
  entryId: string;
  activity: string;
  from: string | null;
  to: string | null;
  cause: string;
  pass: number;
}

/** One master pass; ordinal is run-wide, passInSpec the number a reader is shown. */
export interface RunPass {
  ordinal: number;
  passInSpec: number;
  passInStep: number | null;
  openedBecause: string | null;
  endedBecause: string;
  reengageReason: string | null;
  verdictEmitted: boolean | null;
  criteriaMet: number | null;
  criteriaTotal: number | null;
  criteria: RunPassCriterion[] | null;
  gateLine: string | null;
  actionablePending: number | null;
  unbackedDone: number | null;
  endedAt: string | null;
  stepsMoved: RunPassStepMoved[];
  costUsd: number;
  calls: number;
}

export interface RunPassSpec {
  specId: string;
  passes: RunPass[];
  outsidePasses: RunPassCost;
}

export interface RunPasses {
  runId: string;
  specs: RunPassSpec[];
  derive: RunPassCost;
  pr: RunPassCost;
  other: RunPassCost;
  notAttributed: RunPassCost;
}

/** ticket | question | pr-review | spec-cut | conversation */
export type TicketConversationSource = string;

/** How a tracker or conversation text was written, as its source names it. */
export type TicketTextFormat = "html" | "markdown" | "text";

/** Where the ticket text came from: its tracker now, an attempt's copy, or neither. */
export type TicketTextSource = "tracker" | "snapshot" | "unavailable";

/** Why the tracker could not be read — a class, never the exception's text. */
export type TicketTextReason = "not-found" | "unauthorized" | "unreachable" | "project-not-configured";

/** GET /api/tickets/{project}/{ticketId}/text — the ticket itself. */
export interface TicketText {
  source: TicketTextSource;
  title: string | null;
  description: string | null;
  descriptionFormat: TicketTextFormat;
  acceptanceCriteria: string | null;
  criteriaFormat: TicketTextFormat;
  workItemType: string | null;
  state: string | null;
  labels: string[] | null;
  assignee: string | null;
  webUrl: string | null;
  /** When the tracker was read, or when the attempt kept its copy. */
  at: string | null;
  runId?: string | null;
  attempt?: number | null;
  reason?: TicketTextReason | null;
}

export interface TicketConversationEntry {
  id: string;
  sourceId: string | null;
  prKey: string | null;
  source: TicketConversationSource;
  /** edited | answer | default-answer | command-answer | comment | turn | question | hand-back | cut-review | spec-set | … */
  kind: string;
  /** person | agent | system | reviewer */
  role: string;
  author: string | null;
  isOurs: boolean;
  at: string;
  attemptRunId: string | null;
  group: string | null;
  text: string | null;
  file?: string | null;
  line?: number | null;
  detail?: unknown;
  url?: string | null;
  format: TicketTextFormat;
}

export interface TicketConversationAttempt {
  runId: string;
  number: number;
  cause: AttemptCause | null;
  revision: TicketAttemptRevision | null;
  demandEntryId?: string | null;
}

export interface TicketConversation {
  project: string;
  ticketId: string;
  entries: TicketConversationEntry[];
  attempts: TicketConversationAttempt[];
  sessionId: string | null;
  openDialogId: string | null;
  proposal: {
    kind: string;
    /** 2026-10-13-8762t: ratifiedMock is the mock version a person ratified for the draft's spec. */
    drafts: Array<{ specId: string; goal: string; repos: string[]; done: string[]; ratifiedMock?: number | null; yaml?: string | null }>;
    /** 2026-10-13-8762i: what still stands, every review round, and what is not reviewed yet. */
    findings?: SpecDialogProposalFinding[];
    reviewRounds?: SpecDialogReviewRound[];
    notReviewed?: string[] | null;
    /** 2026-10-28-7a69c: the comment proposed for the ticket; absent for every other kind. */
    comment?: string | null;
    /** 2026-11-10-ccd9: the id the page's Approve sends, naming exactly this proposal. */
    proposalId?: string | null;
    /** 2026-11-10-d854b: the operator's open questions and what the proposing turn spent. */
    questions?: SpecDialogOpenQuestion[];
    spend?: SpecDialogSpend | null;
    /** 2026-11-19-1b72c: the master leads filing (bf77) — the decision waits for filingOffer, its line. */
    offerLed?: boolean;
    filingOffer?: string | null;
  } | null;
  transcriptHidden: boolean;
  threadUnavailable: boolean;
}

// 2026-10-13-8762l: every pre-build review round of a ticket (GET …/reviews, runs.read) — each attempt's
// rounds and the approved set's design-conversation rounds, already keyed by filed ids. Evidence strings are
// as stored ("repo/path:line [Aid]" or "repo search:'pattern' [Aid]") and are rendered, never parsed.

export interface TicketReviewCut {
  specId: string | null;
  register: string;
  quote: string;
  replacement: string | null;
  evidence: string;
}

export interface TicketReviewFinding {
  text: string;
  evidence: string;
}

export interface TicketReviewer {
  reviewer: number;
  /** null where a conversation round's reviewer was not taken. */
  verdict: string | null;
  cuts: TicketReviewCut[];
  findings: TicketReviewFinding[];
  evidenceProblems: SpecEvidenceProblem[];
  residues: SpecReviewResidue[];
}

/** scope "spec" | "series" (a run's) | "conversation"; a conversation round carries its merged lists at round
 *  level and its reviewers' verdicts only, and its specId "series" is the set's contract review. */
export interface TicketReviewRound {
  scope: string;
  specId: string | null;
  round: number;
  verdict: string;
  reviewers: TicketReviewer[];
  cuts: TicketReviewCut[];
  findings: TicketReviewFinding[];
  residues: SpecReviewResidue[];
  revisionNumber: number | null;
  at: string | null;
}

export interface TicketReviewAttempt {
  runId: string;
  number: number;
  rounds: TicketReviewRound[];
}

export interface TicketReviews {
  project: string;
  ticketId: string;
  attempts: TicketReviewAttempt[];
  conversation: { approvalAt: string | null; rounds: TicketReviewRound[] } | null;
}

// 2026-10-13-8762q: a ticket's defaults (GET …/defaults, runs.read) — those its runs took and those of the
// design conversation bound to it, in the server's order: pending holding the series, pending, decided.

/** pending | ratified | overruled */
export type DefaultVerdict = string;

export interface TicketDefault {
  id: number;
  runId: string;
  /** The attempt number of its run; null for a run that is not an attempt and for a design turn's row. */
  attempt: number | null;
  /** The design conversation that took it; null in a coding run. */
  conversation: string | null;
  specId: string | null;
  /** A conversation row's text is null unless the caller may read the transcript. */
  question: string | null;
  chosen: string | null;
  alternatives: string[] | null;
  why: string | null;
  holdsSeries: boolean;
  /** decision | memory-proposal */
  kind: string;
  pointerPath: string | null;
  takenAt: string;
  verdict: DefaultVerdict;
  verdictBy: string | null;
  verdictAt: string | null;
  verdictNote: string | null;
  /** A memory proposal of a finished run: whether that run left a pull request; null otherwise. */
  landed: boolean | null;
}

export interface TicketDefaults {
  pending: number;
  pendingHoldingSeries: number;
  entries: TicketDefault[];
}

/** One item of a verdict batch (POST …/defaults/verdicts, runs.control). */
export interface DefaultVerdictItem {
  id: number;
  verdict: "ratified" | "overruled";
  note?: string | null;
}

export type DefaultVerdictAnswer =
  | { kind: "applied"; applied: number[]; alreadyDecided: { id: number; verdict: DefaultVerdict }[] }
  | { kind: "refused"; text: string };

// 2026-10-13-9a59r: what approving the ticket's open proposal would do (GET …/approval-preview,
// dialog.write; 404 when no proposal is open) — 9a59l's effect and per-spec dispositions, 9a59m's start arm.

/** bug-ticket | follow-up-closed | amend-never-worked | refused-over-cap | refused | continue */
export type TicketApprovalEffect = string;

/** start-now | wait-for-run | refused-question-pending | recorded-without-runs-control | answers-handback */
export type TicketStartArm = string;

export interface TicketContinuationSpec {
  specId: string;
  goal: string;
  /** kept | recut | appended | dropped */
  disposition: string;
  note?: string | null;
}

export interface TicketApprovalPreview {
  project: string;
  ticketId: string;
  effect: TicketApprovalEffect;
  reason: string;
  executed: number;
  unstarted: number;
  basisRunId: string | null;
  specs: TicketContinuationSpec[];
  start?: { kind: TicketStartArm; runId?: string | null } | null;
}

/** Every 409 of POST /api/runs/{runId}/retry (2026-10-13-9a59n). */
export interface RetryRefusal {
  /** not-latest | handed-back | not-finished | delivered | closed-for-work | starting */
  reason: string;
  text: string;
  project: string;
  ticketId: string;
}

// 2026-10-13-9a59s: GET /api/runs/{runId}/compute (RunComputeRecordView, 9a59i + 9a59j) — every sandbox the
// run spawned with how it ended, the sandboxes no row counts, and each launch as a segment with its park.

/** exited | oom-killed | vanished | gone | released-at-park | released-at-requeue | released-at-end | unobserved */
export type SandboxEndReason = string;

export interface RunComputeSpawn {
  repo: string;
  spawnedAt: string | null;
  /** Null while open, and for an unobserved spawn (no close event reached it). */
  disposedAt: string | null;
  memory: string | null;
  endReason: SandboxEndReason | null;
  exitCode: number | null;
  oomKilled: boolean | null;
}

/** Who a parked segment waited on; kind null when neither a question nor a hand-back sits inside it. */
export interface RunComputePark {
  /** question | handback | null */
  kind: string | null;
  askedAt: string | null;
  questionId: string | null;
  /** A hand-back's answer is the cause of the ticket's next attempt. */
  answeredAt: string | null;
  answeredBy: string | null;
  resumedAt: string | null;
}

/** One launch of the run. endedAt null = open; endStatus "queued" is a capacity wait, never a park. */
export interface RunComputeSegment {
  startedAt: string;
  endedAt: string | null;
  endStatus: string | null;
  /** Summed call durations inside the segment — parallel sub-agents overlap, so it may exceed the span. */
  modelMs: number;
  park: RunComputePark | null;
}

export interface RunCompute {
  runId: string;
  spawns: RunComputeSpawn[];
  /** source-scope | browser | preflight — named, never counted. */
  uncounted: Array<{ kind: string; label: string }>;
  segments: RunComputeSegment[];
  unattributedCalls: number;
}

// 2026-10-14-dbcen: one ticket's requires (GET /api/tickets/{project}/{ticketId}/requires). 2026-11-23-849e: the
// requires graph and its view are gone; the series page draws its order and branches.

/** merged | done-by-hand | running | blocked | ready, else the list bucket (idle without a page). */
export type TicketRequirementState = string;

export interface TicketRequirement {
  ticketId: string;
  key: string;
  title: string;
  state: TicketRequirementState;
  hasPage: boolean;
  /** merged | by-hand */
  landedKind?: string | null;
  /** The person's name as stored at marking time. */
  landedBy?: string | null;
  landedAt?: string | null;
  note?: string | null;
}

export interface TicketRequires {
  requires: TicketRequirement[];
  requiredBy: TicketRequirement[];
}

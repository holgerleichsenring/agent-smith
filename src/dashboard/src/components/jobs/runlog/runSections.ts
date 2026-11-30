import type { T } from "@/lib/i18n/translate";
import type { RunStepRow } from "@/lib/runStepsApi";
import type { RunAcceptance } from "@/types/hub-events";

// 2026-11-16-6877b: which section of the run a step's command belongs to, and the states a step and a section read in.
// 2026-11-18-d6d2e: the seven fixed sections this file drew for the ticket page are gone — both pages draw
// runLogSections; what stays is the command table it places steps by, the step and section states, and the check.

export type StepSectionId = "ready" | "spec" | "build" | "verify" | "review" | "check" | "deliver";

const SECTION_OF: Record<string, StepSectionId> = {
  LoadCatalog: "ready", PipelineNameInitializer: "ready", FetchTicket: "ready", ScopeRepos: "ready",
  CheckoutSource: "ready", MoveMetaDirectory: "ready", TryCheckoutSource: "ready", RunPreflight: "ready", SetupRegistryAuth: "ready",
  EnsurePrerequisites: "ready", ProbeTarget: "ready", MaterializeReferenceSets: "ready", BootstrapProject: "ready",
  BootstrapCheck: "ready", BootstrapGate: "ready", LoadCodeMap: "ready", LoadCachedCodeMap: "ready",
  LoadCodingPrinciples: "ready", LoadMemoryIndex: "ready", LoadDesignSystem: "ready", LoadContext: "ready",
  LoadSkills: "ready", LoadRuns: "ready", LoadSwagger: "ready", AcquireSource: "ready", BootstrapDocument: "ready",
  SessionSetup: "ready", PublishProjectLanguage: "ready", GroundSpecDialog: "ready",
  RunConfigPreflight: "ready", PlanFiling: "ready", // 2026-11-17-b6e4b
  Triage: "spec", DeriveSpec: "spec", SpecHandback: "spec", ReviewSpecs: "spec", SpecSequence: "spec",
  SelectSpec: "spec", EmptyPlanCheck: "spec", Approval: "spec", CheckSpecPremises: "spec", SpecGate: "spec",
  Ask: "spec", GeneratePlan: "spec", PlanOpenQuestions: "spec", RatifyScanContract: "spec",
  AnalyzeCode: "build", AgenticExecute: "build", AgenticMaster: "build", MasterOpenQuestions: "build",
  AdminAssistantTurn: "build", // 2026-11-17-f3a8a
  SkillRound: "build", FilterRound: "build", SwitchSkill: "build", RunFinalPhase: "build", GenerateTests: "build",
  GenerateDocs: "build", CompileDiscussion: "build", CommitSpecWork: "build",
  VerifySpec: "verify", RunVerifyPhase: "verify", ConvergenceCheck: "verify",
  PocIntake: "verify", // 2026-11-23-933db: the imported archive checked again
  PocCodeScan: "verify", // 2026-11-23-933dc: the scan gate before the commit
  ReviewSpecDiff: "review", RunReviewPhase: "review",
  WriteSpecRecord: "deliver", WriteRunResult: "deliver", CommitAndPR: "deliver", PrCrossLink: "deliver",
  PersistWorkBranch: "deliver", DeliverOutput: "deliver", InitCommit: "deliver", InitComplete: "deliver", CompletePullRequests: "deliver", RefreshBranchBase: "deliver", DeployToEnvironment: "deliver",
  PostPrComments: "deliver", WriteTickets: "deliver", DeliverFindings: "deliver", FileTickets: "deliver",
  PocSourceCommit: "deliver", // 2026-11-23-933dc: the scanned PoC committed to its folder
  PocPipelineBuild: "deliver", PocTargetInstall: "deliver", // 2026-11-23-933dd: the host builds and pushes; the install writes its pipeline
  SealPocVariables: "deliver", GitOpsCommit: "deliver", // 2026-11-23-933dg / c81eb: sealed variables, the deploy folder committed
  PocRolloutFollow: "deliver", // 2026-11-23-c81ec: Argo CD followed until the live Deployment matches the commit
};

/** 2026-11-17-6d9eb: the step section a command belongs to, or undefined for a command the table does not name. */
export function commandSection(row: RunStepRow): StepSectionId | undefined {
  return SECTION_OF[commandKey(row)];
}

/** "AgenticMasterCommand:portal-api" and "AgenticMaster" both name AgenticMaster. */
export function commandKey(row: RunStepRow): string {
  const name = row.commandName ?? row.stepName;
  const base = name.includes(":") ? name.slice(0, name.indexOf(":")) : name;
  return base.endsWith("Command") ? base.slice(0, -"Command".length) : base;
}

/** done = green, warn = a finding or running (amber), bad = a step failed (red), pending = hollow. */
export type SectionState = "done" | "warn" | "running" | "bad" | "pending" | "quiet";

export function stepState(row: RunStepRow): SectionState {
  if (row.status === "failed" || row.status === "error") return "bad";
  if (row.status === "running") return "running";
  if (row.hasFinding) return "warn";
  return row.status ? "done" : "pending";
}

/** A failed step outranks a running one, which outranks a finding; a section of unreached steps is pending. */
export function sectionState(rows: RunStepRow[]): SectionState {
  const reached = rows.filter((r) => !r.planned && r.status);
  if (reached.length === 0) return "pending";
  const states = reached.map(stepState);
  for (const s of ["bad", "running", "warn"] as const) if (states.includes(s)) return s;
  return "done";
}

export interface RunCheck {
  state: SectionState;
  summary: string;
  title: string;
}

/** The check section from the run's acceptance verdicts: red when one is unmet or an account went unmeasured, amber when
 *  one is unproven. 2026-11-19-1b72c: null when the run recorded no verdict, no report and no unmeasured account — the
 *  per-criterion verdict was retired (2026-11-18-98fa), so such a run has no check to show, not a "no verdict" line. */
export function checkOf(t: T, acceptance: RunAcceptance | null | undefined): RunCheck | null {
  const check = recordedCheck(t, acceptance);
  const unmeasured = acceptance?.unmeasured?.length ?? 0;
  if (unmeasured === 0) return check;
  const words = unmeasuredWords(t, unmeasured);
  return { state: "bad", summary: check ? `${check.summary} · ${words}` : words, title: check?.title ?? t("runs.log.check.title") };
}

/** 2026-11-22-7103a: "1 report", "2 reports · 3 follow-ups" — what the masters wrote, counted; never "reported", which
 *  read as a verdict. */
export function reportCount(t: T, acceptance: RunAcceptance): string {
  const n = acceptance.reports?.length ?? 0;
  const follow = acceptance.followUps?.length ?? 0;
  const reports = n === 0 ? t("runs.log.check.noReport") : t("runs.log.check.reports", { count: n });
  return follow > 0 ? `${reports} · ${t("runs.log.check.followUps", { count: follow })}` : reports;
}

/** "1 account not measured". */
export function unmeasuredWords(t: T, n: number): string {
  return t("runs.log.check.unmeasured", { count: n });
}

function recordedCheck(t: T, acceptance: RunAcceptance | null | undefined): RunCheck | null {
  const criteria = acceptance?.criteria ?? [];
  // 2026-11-18-98fa: masters that wrote a report judged no line — the section is their report.
  // 2026-11-22-7103a: a report is no verdict — grey, never the green of a pass.
  if (criteria.length === 0 && acceptance?.reports?.length) return { state: "quiet", summary: reportCount(t, acceptance), title: t("runs.story.title.report") };
  if (criteria.length === 0) return null;
  // A run stored before 98fa keeps its recorded verdicts and their count (98fa: "Runs stored before keep their counts").
  const met = criteria.filter((c) => c.status === "met").length;
  const summary = t("runs.log.check.met", { met, total: criteria.length });
  const state = criteria.some((c) => c.status === "unmet") ? "bad" : criteria.some((c) => c.status === "unproven") ? "warn" : "done";
  return { state, summary, title: t("runs.log.check.title") };
}

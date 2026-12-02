import { commandKey } from "@/components/jobs/runlog/runSections";
import type { T, TextKey } from "@/lib/i18n/translate";
import { stepLook, type ChainLook } from "@/lib/pocChain";
import type { PocActRun, PocClusterAct } from "@/lib/pocsApi";
import type { RunStepRow } from "@/lib/runStepsApi";

// 2026-12-02-8d8d: how an act's run reads in the cluster card. Its steps are the run's own (every step but the internal
// ones, in the order the server announced them); only their words are the dashboard's: a step the PoC story knows keeps
// the story's name, any other step its server display name.

export interface ActStep {
  key: string;
  /** 2026-12-02-d593: the step's command without its suffix ("GitOpsCommit"). */
  command: string;
  label: string;
  look: ChainLook;
  seconds: number | null;
  /** The running step's sentence, or a failed step's own message. */
  line: string | null;
}

const LABELS: Record<string, TextKey> = {
  PocAct: "pocs.act.step.act",
  SealPocVariables: "pocs.story.stage.seal",
  GitOpsCommit: "pocs.story.stage.gitops",
  PocRolloutFollow: "pocs.story.stage.rollout",
  PocRemove: "pocs.act.step.remove", // 2026-12-02-7754
};

const RUNNING: Record<string, TextKey> = {
  PocAct: "pocs.act.step.act.running",
  SealPocVariables: "pocs.story.seal.running",
  GitOpsCommit: "pocs.story.gitops.running",
  PocRolloutFollow: "pocs.act.step.rollout.running",
  PocRemove: "pocs.act.step.remove.running",
};

/** The act run's steps as the card shows them. */
export function actSteps(t: T, rows: RunStepRow[]): ActStep[] {
  return rows.filter((row) => row.stepClass !== "internal").map((row) => {
    const key = commandKey(row);
    const look = stepLook(row);
    const label = LABELS[key] ? t(LABELS[key]) : row.displayName ?? row.stepName;
    const line = look === "running" ? t(RUNNING[key] ?? "pocs.act.step.running") : look === "bad" ? row.resultMessage : null;
    return { key: `${row.stepIndex}-${key}`, command: key, label, look, seconds: look === "pending" ? null : row.durationSeconds, line };
  });
}

const RUNNING_HEAD: Record<PocClusterAct, TextKey> = {
  stop: "pocs.act.running.stop", start: "pocs.act.running.start", rollback: "pocs.act.running.rollback", apply: "pocs.act.running.apply",
  delete: "pocs.act.running.delete", remove: "pocs.act.running.remove",
};
const DONE_HEAD: Record<PocClusterAct, TextKey> = {
  stop: "pocs.act.done.stop", start: "pocs.act.done.start", rollback: "pocs.act.done.rollback", apply: "pocs.act.done.apply",
  delete: "pocs.act.done.delete", remove: "pocs.act.done.remove",
};
const FAILED_HEAD: Record<PocClusterAct, TextKey> = {
  stop: "pocs.act.failed.stop", start: "pocs.act.failed.start", rollback: "pocs.act.failed.rollback", apply: "pocs.act.failed.apply",
  delete: "pocs.act.failed.delete", remove: "pocs.act.failed.remove",
};

/** The act's name as its button says it: "Apply", "Roll back", "Delete deployment", "Delete PoC". */
export const ACT_LABEL: Record<PocClusterAct, TextKey> = {
  stop: "pocs.detail.act.stop", start: "pocs.detail.act.start", rollback: "pocs.detail.act.rollback", apply: "pocs.detail.act.apply",
  delete: "pocs.detail.act.delete", remove: "pocs.detail.act.remove",
};

/** The card's headline for an act by its outcome: "Applying the current settings", "Applied", "Apply didn't go through". */
export function actHead(t: T, act: PocClusterAct, outcome: PocActRun["outcome"], expiry = false): string {
  if (outcome === "running") return t(RUNNING_HEAD[act]);
  if (outcome === "failed") return t(FAILED_HEAD[act]);
  if (!expiry) return t(DONE_HEAD[act]);
  return t(act === "delete" ? "pocs.act.done.expiryDelete" : "pocs.act.done.expiry");
}

/** Whole seconds between two ISO times (the second defaults to now); 0 when either does not parse. */
export function secondsBetween(from: string, to: string | null, nowMs: number): number {
  const start = new Date(from).getTime();
  const end = to ? new Date(to).getTime() : nowMs;
  return Number.isNaN(start) || Number.isNaN(end) ? 0 : Math.max(0, Math.round((end - start) / 1000));
}

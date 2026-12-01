import { commandKey } from "@/components/jobs/runlog/runSections";
import type { TextKey } from "@/lib/i18n/translate";
import type { RunStepRow } from "@/lib/runStepsApi";

// 2026-12-01-7cfbc: one revision's way from upload to its live address, as ten stages. The poc-deploy run's steps decide
// each stage when they were read; without them (no run yet, or the read failed) the revision itself decides as far as it
// can. A stage after one that failed was not reached. Pure: the story, the revision strip and the Rollout page's pipeline
// jobs all read this one model.

export type ChainLook = "done" | "running" | "pending" | "bad";

export const CHAIN_STAGES = [
  "upload", "codeScan", "sourceCommit", "build", "imageScan", "push", "seal", "gitops", "rollout", "live",
] as const;

export type ChainStageId = (typeof CHAIN_STAGES)[number];

/** What the chain needs of a revision; the revision row and the revision page's answer both carry it. */
export interface ChainRevision {
  state: string;
  blockedStage?: string | null;
  commitSha: string | null;
  digest?: string | null;
  rolloutState?: string | null;
  rolloutAt?: string | null;
  uploadedAt?: string | null;
  /** This revision is the one the PoC runs. */
  current?: boolean;
}

export interface ChainStage {
  id: ChainStageId;
  look: ChainLook;
  sentence: TextKey;
  values?: Record<string, string>;
  /** A failed step's own sentence, when no block explains the failure. */
  message?: string | null;
  /** How long the step took. */
  seconds?: number | null;
  /** When it happened (the upload, a settled rollout). */
  at?: string | null;
  /** The live address, on the live stage once the PoC serves it. */
  url?: string | null;
}

const COMMAND: Partial<Record<ChainStageId, string>> = {
  upload: "PocIntake", codeScan: "PocCodeScan", sourceCommit: "PocSourceCommit", build: "PocPipelineBuild",
  seal: "SealPocVariables", gitops: "GitOpsCommit", rollout: "PocRolloutFollow",
};

const BAD_STATUSES = new Set(["failed", "error", "cancelled"]);

/** A step's look: unreached pending, then running, failed (error and cancelled too) bad, any other end done. */
export function stepLook(row: RunStepRow | undefined): ChainLook {
  if (!row || row.planned || !row.status) return "pending";
  if (row.status === "running") return "running";
  return BAD_STATUSES.has(row.status) ? "bad" : "done";
}

type Looks = Record<Exclude<ChainStageId, "live">, ChainLook>;

function pipelineLooks(build: ChainLook, imageBlocked: boolean): [ChainLook, ChainLook, ChainLook] {
  if (build === "done") return ["done", "done", "done"];
  if (build === "bad") return imageBlocked ? ["done", "bad", "pending"] : ["bad", "pending", "pending"];
  return [build, "pending", "pending"];
}

function looksFromSteps(revision: ChainRevision, steps: RunStepRow[]): Looks {
  const look = (id: ChainStageId) => stepLook(steps.find((row) => commandKey(row) === COMMAND[id]));
  const imageBlocked = revision.state === "blocked" && revision.blockedStage === "image";
  const [build, imageScan, push] = pipelineLooks(look("build"), imageBlocked);
  return {
    upload: look("upload"), codeScan: look("codeScan"), sourceCommit: look("sourceCommit"), build, imageScan, push,
    seal: look("seal"), gitops: look("gitops"), rollout: look("rollout"),
  };
}

function looksFromRevision(revision: ChainRevision): Looks {
  const { state, blockedStage, commitSha, rolloutState } = revision;
  const codeBlocked = state === "blocked" && blockedStage !== "image";
  const imageBlocked = state === "blocked" && blockedStage === "image";
  const scanned = !!commitSha || imageBlocked || state === "overruled" || state === "built";
  const [build, imageScan, push] = pipelineLooks(state === "built" ? "done" : imageBlocked ? "bad" : "pending", imageBlocked);
  const rolledOut: ChainLook = rolloutState ? "done" : "pending";
  return {
    upload: state === "refused" ? "bad" : state === "admitted" ? "pending" : "done",
    codeScan: codeBlocked ? "bad" : scanned ? "done" : "pending",
    sourceCommit: commitSha ? "done" : "pending",
    build, imageScan, push, seal: rolledOut, gitops: rolledOut,
    rollout: rolloutState === "healthy" ? "done" : rolloutState === "failed" ? "bad" : "pending",
  };
}

/** The ten stages of one revision. */
export function pocChain(revision: ChainRevision, steps: RunStepRow[] | null, url: string | null): ChainStage[] {
  const read = steps !== null && steps.length > 0;
  const looks = read ? looksFromSteps(revision, steps) : looksFromRevision(revision);
  const row = (id: ChainStageId) => (read ? steps.find((s) => commandKey(s) === COMMAND[id]) : undefined);
  const stages: ChainStage[] = CHAIN_STAGES.filter((id) => id !== "live").map((id) => {
    const look = looks[id as keyof Looks];
    const step = id === "imageScan" || id === "push" ? undefined : row(id);
    return {
      id, look, ...sentenceOf(id, look, revision),
      message: look === "bad" && !blockedHere(id, revision) ? step?.resultMessage ?? null : null,
      seconds: step && look !== "pending" ? step.durationSeconds : null,
      at: id === "upload" ? revision.uploadedAt ?? null : id === "rollout" && look === "done" ? revision.rolloutAt ?? null : null,
    };
  });
  stages.push(liveStage(revision, looks.rollout, url));
  return notReachedAfterTheFirstBad(stages);
}

function blockedHere(id: ChainStageId, revision: ChainRevision): boolean {
  if (revision.state !== "blocked") return false;
  return revision.blockedStage === "image" ? id === "imageScan" : id === "codeScan";
}

function sentenceOf(id: ChainStageId, look: ChainLook, revision: ChainRevision): Pick<ChainStage, "sentence" | "values"> {
  if (look === "bad") return { sentence: blockedHere(id, revision) ? "pocs.story.blocked" : "pocs.story.failed" };
  if (look === "done" && id === "sourceCommit" && revision.commitSha)
    return { sentence: "pocs.story.sourceCommit.sha", values: { sha: revision.commitSha.slice(0, 7) } };
  if (look === "done" && id === "push" && revision.digest)
    return { sentence: "pocs.story.push.digest", values: { digest: `${revision.digest.slice(0, 15)}…` } };
  return { sentence: `pocs.story.${id}.${look}` as TextKey };
}

function liveStage(revision: ChainRevision, rollout: ChainLook, url: string | null): ChainStage {
  if (rollout !== "done") return { id: "live", look: "pending", sentence: "pocs.story.live.pending" };
  if (!revision.current) return { id: "live", look: "done", sentence: "pocs.story.live.past" };
  return url
    ? { id: "live", look: "done", sentence: "pocs.story.live.done", url }
    : { id: "live", look: "done", sentence: "pocs.story.live.notServing" };
}

function notReachedAfterTheFirstBad(stages: ChainStage[]): ChainStage[] {
  const first = stages.findIndex((stage) => stage.look === "bad");
  if (first < 0) return stages;
  return stages.map((stage, i) =>
    i > first ? { ...stage, look: "pending", sentence: "pocs.story.notReached", values: undefined, url: null, at: null, seconds: null } : stage);
}

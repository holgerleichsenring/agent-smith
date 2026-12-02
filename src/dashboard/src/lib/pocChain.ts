import { commandKey } from "@/components/jobs/runlog/runSections";
import type { TextKey } from "@/lib/i18n/translate";
import type { RunStepRow } from "@/lib/runStepsApi";
import { scanLook, type PocScanFacts } from "@/lib/pocScans";

// 2026-12-01-7cfbc: one revision's way from upload to its live address, as ten stages. The poc-deploy run's steps decide
// each stage when they were read; without them (no run yet, or the read failed) the revision itself decides as far as it
// can. A stage after one that failed was not reached. Pure: the story, the revision strip and the Rollout page's pipeline
// jobs all read this one model.

// 2026-12-02-d5ff: "note" — committed, Argo CD not connected, so nobody followed it; "warn" — Argo CD refused to be read.
// Neither is a failure: nothing after them is "not reached".
export type ChainLook = "done" | "running" | "pending" | "bad" | "note" | "warn";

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
  /** 2026-12-02-d5ff: the address that answered after a follow without Argo CD. */
  liveUrl?: string | null;
  uploadedAt?: string | null;
  /** This revision is the one the PoC runs. */
  current?: boolean;
  /** 2026-12-02-765fe: the server's scan facts; when present they decide the two scan stages. */
  scans?: PocScanFacts | null;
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

/** 2026-12-02-d5ff: a rollout Argo CD did not follow reads as a note or a warning, whatever its step's end. */
function notFollowedLook(revision: ChainRevision): ChainLook | null {
  return revision.rolloutState === "unfollowed" ? "note" : revision.rolloutState === "refused" ? "warn" : null;
}

function looksFromSteps(revision: ChainRevision, steps: RunStepRow[]): Looks {
  const look = (id: ChainStageId) => stepLook(steps.find((row) => commandKey(row) === COMMAND[id]));
  const imageBlocked = revision.state === "blocked" && revision.blockedStage === "image";
  const [build, imageScan, push] = pipelineLooks(look("build"), imageBlocked);
  const rollout = look("rollout");
  return {
    upload: look("upload"), codeScan: look("codeScan"), sourceCommit: look("sourceCommit"), build, imageScan, push,
    seal: look("seal"), gitops: look("gitops"), rollout: rollout === "done" ? notFollowedLook(revision) ?? rollout : rollout,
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
    rollout: rolloutState === "healthy" ? "done" : rolloutState === "failed" ? "bad" : notFollowedLook(revision) ?? "pending",
  };
}

/** The ten stages of one revision. */
export function pocChain(revision: ChainRevision, steps: RunStepRow[] | null, url: string | null): ChainStage[] {
  const read = steps !== null && steps.length > 0;
  const looks = withScans(read ? looksFromSteps(revision, steps) : looksFromRevision(revision), revision.scans);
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

/** 2026-12-02-765fe: one path — the server's scan facts decide the code and image scan stages wherever they are sent. */
function withScans(looks: Looks, scans: PocScanFacts | null | undefined): Looks {
  return scans ? { ...looks, codeScan: scanLook(scans.code), imageScan: scanLook(scans.image) } : looks;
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
  if (rollout === "note" || rollout === "warn") return answeredStage(revision, url);
  if (rollout !== "done") return { id: "live", look: "pending", sentence: "pocs.story.live.pending" };
  if (!revision.current) return { id: "live", look: "done", sentence: "pocs.story.live.past" };
  return url
    ? { id: "live", look: "done", sentence: "pocs.story.live.done", url }
    : { id: "live", look: "done", sentence: "pocs.story.live.notServing" };
}

// 2026-12-02-d5ff: without Argo CD the address check decides Live — done once it answered, else waiting with a sentence.
function answeredStage(revision: ChainRevision, url: string | null): ChainStage {
  if (!revision.liveUrl) return { id: "live", look: "pending", sentence: "pocs.story.live.unconfirmed" };
  if (!revision.current) return { id: "live", look: "done", sentence: "pocs.story.live.past" };
  return { id: "live", look: "done", sentence: "pocs.story.live.answered", url: url ?? revision.liveUrl };
}

function notReachedAfterTheFirstBad(stages: ChainStage[]): ChainStage[] {
  const first = stages.findIndex((stage) => stage.look === "bad");
  if (first < 0) return stages;
  return stages.map((stage, i) =>
    i > first ? { ...stage, look: "pending", sentence: "pocs.story.notReached", values: undefined, url: null, at: null, seconds: null } : stage);
}

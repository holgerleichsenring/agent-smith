import { describe, expect, it } from "vitest";
import type { RunStepRow } from "@/lib/runStepsApi";
import { pocChain, stepLook, type ChainRevision, type ChainStage } from "../pocChain";

// 2026-12-01-7cfbc: one revision's ten stages, from the poc-deploy run's steps or, without them, from the revision.

const COMMANDS = [
  "PocIntakeCommand", "PocCodeScanCommand", "PocSourceCommitCommand", "PocPipelineBuildCommand",
  "SealPocVariablesCommand", "GitOpsCommitCommand", "PocRolloutFollowCommand",
];

function step(i: number, status: string | null, over: Partial<RunStepRow> = {}): RunStepRow {
  return {
    stepIndex: i, stepName: COMMANDS[i], displayName: null, commandName: COMMANDS[i], planned: status === null, status,
    durationSeconds: status ? 12 : null, resultMessage: null, llmCalls: 0, costUsd: 0, sandboxCommands: 0, subAgents: 0, ...over,
  };
}

/** Steps: the given statuses in order, the rest planned. */
function steps(...statuses: (string | null)[]): RunStepRow[] {
  return COMMANDS.map((_, i) => step(i, statuses[i] ?? null));
}

const REVISION: ChainRevision = {
  state: "built", commitSha: "1111111aaaa", digest: "sha256:" + "c".repeat(64), rolloutState: "healthy",
  rolloutAt: "2026-12-01T10:00:00Z", uploadedAt: "2026-12-01T09:50:00Z", current: true,
};

const looks = (stages: ChainStage[]) => stages.map((stage) => stage.look);

describe("pocChain", () => {
  it("pocChain_PipelineRunning_BuildRunsLaterStagesWait", () => {
    const stages = pocChain({ ...REVISION, state: "validated", digest: null, rolloutState: null }, steps("success", "success", "success", "running"), null);
    expect(looks(stages)).toEqual(["done", "done", "done", "running", "pending", "pending", "pending", "pending", "pending", "pending"]);
    expect(stages[4].sentence).toBe("pocs.story.imageScan.pending");
  });

  it("pocChain_EverythingDoneHealthyCurrent_TenDoneLiveCarriesTheUrl", () => {
    const stages = pocChain(REVISION, steps(...COMMANDS.map(() => "success")), "https://todo.example");
    expect(looks(stages)).toEqual(Array(10).fill("done"));
    expect(stages[9]).toMatchObject({ id: "live", url: "https://todo.example", sentence: "pocs.story.live.done" });
    expect(stages[2]).toMatchObject({ sentence: "pocs.story.sourceCommit.sha", values: { sha: "1111111" } });
    expect(stages[0].at).toBe("2026-12-01T09:50:00Z");
    expect(stages[1].seconds).toBe(12);
  });

  it("pocChain_CodeScanFailedOnABlockedRevision_BlockedAndLaterNotReached", () => {
    const stages = pocChain({ ...REVISION, state: "blocked", blockedStage: "code", rolloutState: null },
      [step(0, "success"), step(1, "failed", { resultMessage: "1 finding blocks it" })], null);
    expect(stages[1]).toMatchObject({ look: "bad", sentence: "pocs.story.blocked", message: null });
    expect(stages.slice(2).every((stage) => stage.look === "pending" && stage.sentence === "pocs.story.notReached")).toBe(true);
  });

  it("pocChain_PipelineFailedBlockedAtTheImage_BuildDoneImageScanBad", () => {
    const stages = pocChain({ ...REVISION, state: "blocked", blockedStage: "image", rolloutState: null },
      steps("success", "success", "success", "failed"), null);
    expect(looks(stages).slice(3, 6)).toEqual(["done", "bad", "pending"]);
    expect(stages[4].sentence).toBe("pocs.story.blocked");
  });

  it("pocChain_UnexplainedFailure_CarriesTheResultMessage", () => {
    const stages = pocChain({ ...REVISION, rolloutState: null },
      steps("success", "success", "success", "success", "failed"), null);
    expect(looks(stages).slice(0, 6)).toEqual(["done", "done", "done", "done", "done", "done"]);
    expect(stages[6].look).toBe("bad");
    const withMessage = pocChain({ ...REVISION, rolloutState: null },
      [...steps("success", "success", "success", "success").slice(0, 4), step(4, "failed", { resultMessage: "no seal key" })], null);
    expect(withMessage[6]).toMatchObject({ look: "bad", sentence: "pocs.story.failed", message: "no seal key" });
  });

  it("pocChain_CancelledStep_IsBad", () => {
    expect(stepLook(step(0, "cancelled"))).toBe("bad");
    expect(stepLook(step(0, "error"))).toBe("bad");
    expect(stepLook(undefined)).toBe("pending");
  });

  it("pocChain_NoSteps_TheRevisionDecides", () => {
    expect(looks(pocChain(REVISION, null, null))).toEqual([...Array(9).fill("done"), "done"]);
    expect(pocChain(REVISION, null, null)[9].sentence).toBe("pocs.story.live.notServing");
    expect(pocChain({ ...REVISION, current: false }, [], null)[9].sentence).toBe("pocs.story.live.past");
    const refused = pocChain({ ...REVISION, state: "refused", commitSha: null, rolloutState: null }, null, null);
    expect(refused[0].look).toBe("bad");
    expect(refused[1].sentence).toBe("pocs.story.notReached");
  });

  // 2026-12-02-d5ff: a rollout Argo CD did not follow is a note (not connected) or a warning (refused), never bad; Live is
  // decided by the address check.
  it("pocChain_Unfollowed_RolloutIsANote_LiveWaitsWithoutAnAnswer", () => {
    const stages = pocChain({ ...REVISION, rolloutState: "unfollowed" }, steps(...COMMANDS.map(() => "success")), "https://todo.example");
    expect(stages[8]).toMatchObject({ id: "rollout", look: "note", sentence: "pocs.story.rollout.note" });
    expect(stages[9]).toMatchObject({ id: "live", look: "pending", sentence: "pocs.story.live.unconfirmed" });
    expect(looks(stages)).not.toContain("bad");
  });

  it("pocChain_Refused_AddressAnswered_RolloutWarnsLiveIsDone", () => {
    const stages = pocChain({ ...REVISION, rolloutState: "refused", liveUrl: "http://todo.example" }, steps(...COMMANDS.map(() => "success")), "http://todo.example");
    expect(stages[8]).toMatchObject({ look: "warn", sentence: "pocs.story.rollout.warn" });
    expect(stages[9]).toMatchObject({ look: "done", sentence: "pocs.story.live.answered", url: "http://todo.example" });
  });

  it("pocChain_Refused_WithoutSteps_ReadsFromTheRevision", () => {
    const stages = pocChain({ ...REVISION, rolloutState: "refused" }, null, null);
    expect(stages[8].look).toBe("warn");
    expect(stages[9].sentence).toBe("pocs.story.live.unconfirmed");
  });
});

// 2026-12-02-765fe: one path — when the server sends its scan facts they decide the two scan stages, steps or not.
describe("pocChain with scan facts", () => {
  const fact = (status: string) => ({ status, at: null, seconds: null, blocks: 0, notes: 0, lifted: 0 });

  it("pocChain_ScanFacts_DecideTheScanStages_OverTheSteps", () => {
    const revision: ChainRevision = { ...REVISION, scans: { code: fact("passed"), image: fact("no-report") } };
    const stages = pocChain(revision, steps("completed", "completed", "completed", "completed"), null);

    expect(stages.find((stage) => stage.id === "codeScan")!.look).toBe("done");
    expect(stages.find((stage) => stage.id === "imageScan")!.look).toBe("warn");
  });

  it("pocChain_ScanFacts_BlockedAndNotRun_ReadAsBadAndPending", () => {
    const revision: ChainRevision = { state: "blocked", blockedStage: "code", commitSha: null, scans: { code: fact("blocked"), image: fact("not-run") } };
    const stages = pocChain(revision, null, null);

    expect(stages.find((stage) => stage.id === "codeScan")!.look).toBe("bad");
    expect(stages.find((stage) => stage.id === "imageScan")!.look).toBe("pending");
  });
});

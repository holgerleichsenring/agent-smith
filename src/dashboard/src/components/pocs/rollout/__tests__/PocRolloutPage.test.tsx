import { render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PocRevisionView, PocRolloutView } from "@/lib/pocsApi";
import type { RunStepRow } from "@/lib/runStepsApi";
import { EventType, type RunEvent } from "@/types/hub-events";
import { PocRolloutPage, rolloutEnded } from "../PocRolloutPage";

// 2026-11-23-c81ec: the Rollout page lists the PoC run's steps in order with the host pipeline's three jobs and its link,
// the GitOps commit's link, the rollout step's one line per Argo CD reading, and the PoC's address once it settled.

const getRollout = vi.fn();
const getRevision = vi.fn();
const fetchSteps = vi.fn();
const fetchPage = vi.fn();
const fetchDelta = vi.fn();

vi.mock("@/lib/pocsApi", () => ({
  getPocRollout: (...args: unknown[]) => getRollout(...args),
  getPocRevision: (...args: unknown[]) => getRevision(...args),
}));

vi.mock("@/lib/runStepsApi", () => ({
  fetchRunSteps: (...args: unknown[]) => fetchSteps(...args),
  fetchRunStepEventPage: (...args: unknown[]) => fetchPage(...args),
  fetchRunStepEventDelta: (...args: unknown[]) => fetchDelta(...args),
}));

function rollout(over: Partial<PocRolloutView> = {}): PocRolloutView {
  return {
    pocId: 4, name: "todo", runId: "r-7", revision: 2, state: "ready", rolloutState: "healthy",
    rolloutAt: "2026-11-23T10:05:00Z", url: "https://todo.poc.example.internal",
    pipelineUrl: "https://git.example.internal/platform/poc-source/actions/runs/91",
    sourceCommitSha: "1111111aaaaaaa", gitopsCommitSha: "2222222bbbbbbb",
    gitopsCommitUrl: "https://git.example.internal/platform/poc-source/commit/2222222bbbbbbb", pipeline: "poc-deploy", ...over,
  };
}

function step(stepIndex: number, commandName: string, status: string | null = "success", planned = false): RunStepRow {
  return {
    stepIndex, stepName: commandName, displayName: null, commandName, planned, status, durationSeconds: 1, resultMessage: null,
    llmCalls: 0, costUsd: 0, sandboxCommands: 0, subAgents: 0,
  };
}

const STEPS = [
  step(0, "PocIntakeCommand"), step(1, "PocCodeScanCommand"), step(2, "PocSourceCommitCommand"),
  step(3, "PocPipelineBuildCommand"), step(4, "SealPocVariablesCommand"), step(5, "GitOpsCommitCommand"),
  step(6, "PocRolloutFollowCommand"), step(7, "WriteRunResult"),
];

const REVISION = {
  pocId: 4, name: "todo", revision: 2, latestRevision: 2, state: "built", runId: "r-7", commitSha: "1111111aaaaaaa",
  verdict: { blocks: [], notes: [], isBlocked: false, overrulable: false }, explanation: null, mayOverrule: false, whyNot: null,
  digest: "sha256:" + "c".repeat(64),
} as PocRevisionView;

function reading(detail: string, at: string): RunEvent {
  return { runId: "r-7", type: EventType.L1StepDetail, timestamp: at, stepIndex: 6, origin: "PocRolloutFollow", detail } as RunEvent;
}

beforeEach(() => {
  for (const mock of [getRollout, getRevision, fetchSteps, fetchPage, fetchDelta]) mock.mockReset();
  getRevision.mockResolvedValue(REVISION);
  fetchSteps.mockResolvedValue(STEPS);
  fetchPage.mockImplementation(async (_run: string, stepIndex: number) => ({
    events: stepIndex === 6
      ? [
          reading("sync Synced, health Progressing, image matches, checksum matches, generation 3/3, replicas 0/1", "2026-11-23T10:04:50Z"),
          reading("sync Synced, health Healthy, image matches, checksum matches, generation 3/3, replicas 1/1", "2026-11-23T10:05:00Z"),
        ]
      : [],
    oldestSeq: 1, newestSeq: 2, hasOlder: false,
  }));
});

describe("PocRolloutPage", () => {
  // 2026-12-02-d593: a revision's run is the revision's stepper, one stage per row, with the pipeline link under Build,
  // the GitOps commit under Deployment commit and the Argo CD readings under Rollout.
  it("PocRolloutPage_Settled_ShowsTheRevisionsStepperWithTheLinksAndReadingsUnderTheirStages", async () => {
    getRollout.mockResolvedValue(rollout());
    render(<PocRolloutPage pocId={4} runId="r-7" />);

    expect(await screen.findByTestId("poc-rollout")).toBeInTheDocument();
    expect(getRollout).toHaveBeenCalledWith(4, "r-7", expect.anything());
    expect(fetchSteps).toHaveBeenCalledWith("r-7", expect.anything(), 4); // 2026-12-01-9351b: through the PoC
    const stages = (await screen.findByTestId("poc-rollout-chain")).querySelectorAll(":scope > li");
    expect([...stages].map((li) => li.getAttribute("data-testid"))).toEqual([
      "poc-rollout-chain-upload", "poc-rollout-chain-codeScan", "poc-rollout-chain-sourceCommit", "poc-rollout-chain-build",
      "poc-rollout-chain-imageScan", "poc-rollout-chain-push", "poc-rollout-chain-seal", "poc-rollout-chain-gitops",
      "poc-rollout-chain-rollout", "poc-rollout-chain-live",
    ]);
    expect([...stages].map((li) => li.getAttribute("data-look"))).toEqual([...Array(9).fill("done"), "done"]);
    expect(screen.queryByTestId("poc-rollout-steps")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-rollout-chain-sourceCommit")).toHaveTextContent("Your files are saved as commit 1111111.");
    expect(screen.getByTestId("poc-rollout-story")).toHaveTextContent("Revision 2");
    expect(screen.getByTestId("poc-rollout-story-page")).toHaveAttribute("href", "/pocs/4/revisions/2");
    expect(screen.queryByTestId("poc-rollout-story-rollout-link")).not.toBeInTheDocument();

    expect(screen.getByTestId("poc-rollout-chain-build-pipeline")).toHaveAttribute("href",
      "https://git.example.internal/platform/poc-source/actions/runs/91");
    expect(screen.getByTestId("poc-rollout-chain-gitops-commit")).toHaveAttribute("href",
      "https://git.example.internal/platform/poc-source/commit/2222222bbbbbbb");
    expect(screen.getByTestId("poc-rollout-chain-gitops-commit")).toHaveTextContent("2222222");

    const lines = await screen.findByTestId("poc-rollout-chain-rollout-lines");
    const items = lines.querySelectorAll("li");
    expect(items).toHaveLength(2);
    expect(items[0]).toHaveTextContent("health Progressing");
    expect(items[1]).toHaveTextContent("health Healthy");

    expect(screen.getByTestId("poc-rollout-state")).toHaveTextContent("Healthy");
    expect(screen.getByTestId("poc-rollout-url")).toHaveAttribute("href", "https://todo.poc.example.internal");
  });

  it("PocRolloutPage_FailedBuild_ShowsTheHostsMessageUnderBuild", async () => {
    getRollout.mockResolvedValue(rollout({ rolloutState: null, url: null }));
    getRevision.mockResolvedValue({ ...REVISION, state: "validated", digest: null });
    const failed = { ...step(3, "PocPipelineBuildCommand", "failed"), resultMessage: "The host refused to start the build: no runner." };
    fetchSteps.mockResolvedValue([...STEPS.slice(0, 3), failed, step(4, "SealPocVariablesCommand", null, true)]);
    render(<PocRolloutPage pocId={4} runId="r-7" />);

    const build = await screen.findByTestId("poc-rollout-chain-build");
    expect(build).toHaveAttribute("data-look", "bad");
    expect(build).toHaveTextContent("The host refused to start the build: no runner.");
    expect(screen.getByTestId("poc-rollout-chain-seal")).toHaveTextContent("Not reached.");
    expect(screen.getByTestId("poc-rollout-state")).toHaveTextContent("Failed");
  });

  // 2026-12-02-d593: an act's run is not the ten-stage chain — its own steps, drawn the same way, and the page re-reads
  // while they run although the revision it falls back to settled long ago.
  it("PocRolloutPage_ActRun_ShowsItsOwnStepsAsAStepper_AndReReadsWhileTheyRun", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      getRollout.mockResolvedValue(rollout({ runId: "a-1", pipeline: "poc-stop" }));
      const acting = [step(0, "PocActCommand"), step(1, "SealPocVariablesCommand"), step(2, "GitOpsCommitCommand", "running"),
        step(3, "PocRolloutFollowCommand", null, true)];
      fetchSteps.mockResolvedValue(acting);
      render(<PocRolloutPage pocId={4} runId="a-1" />);

      const act = await screen.findByTestId("poc-rollout-act");
      expect([...act.querySelectorAll(":scope > li")].map((li) => li.getAttribute("data-look"))).toEqual(["done", "done", "running", "pending"]);
      expect(act).toHaveClass("poc-chain");
      expect(screen.getByTestId("poc-rollout-act-0-PocAct")).toHaveTextContent("Desired state");
      expect(screen.getByTestId("poc-rollout-act-2-GitOpsCommit")).toHaveTextContent("Deployment commit");
      expect(screen.getByTestId("poc-rollout-act-2-GitOpsCommit")).toHaveTextContent("The deployment files are being written.");
      expect(screen.getByTestId("poc-rollout-act-2-GitOpsCommit-commit")).toHaveTextContent("2222222");
      expect(screen.queryByTestId("poc-rollout-chain")).not.toBeInTheDocument();
      expect(screen.getByTestId("poc-rollout-state")).toHaveTextContent("Following");

      await vi.advanceTimersByTimeAsync(3100);
      await waitFor(() => expect(getRollout).toHaveBeenCalledTimes(2));
    } finally {
      vi.useRealTimers();
    }
  });

  it("PocRolloutPage_ActRunFailed_ShowsTheStepsMessageInline", async () => {
    getRollout.mockResolvedValue(rollout({ runId: "a-2", pipeline: "poc-stop" }));
    fetchSteps.mockResolvedValue([
      { ...step(0, "PocActCommand", "failed"), resultMessage: "Nothing to stop: the PoC is not running." },
      step(1, "GitOpsCommitCommand", null, true),
    ]);
    render(<PocRolloutPage pocId={4} runId="a-2" />);

    const failed = await screen.findByTestId("poc-rollout-act-0-PocAct");
    expect(failed).toHaveAttribute("data-look", "bad");
    expect(failed).toHaveTextContent("Nothing to stop: the PoC is not running.");
    expect(screen.getByRole("img", { name: "Failed" })).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Not yet" })).toBeInTheDocument();
    expect(screen.getByTestId("poc-rollout-state")).toHaveTextContent("Failed");
  });

  // A queued act run has no steps yet: it is not the current revision's settled way, and the page waits for it.
  it("PocRolloutPage_QueuedActRun_SaysItHasNotStarted_AndReReads", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      getRollout.mockResolvedValue(rollout({ runId: "a-3", pipeline: "poc-stop" }));
      fetchSteps.mockResolvedValue([]);
      render(<PocRolloutPage pocId={4} runId="a-3" />);

      expect(await screen.findByTestId("poc-rollout-waiting")).toHaveTextContent("The run hasn't started yet.");
      expect(screen.queryByTestId("poc-rollout-chain")).not.toBeInTheDocument();
      expect(screen.getByTestId("poc-rollout-state")).toHaveTextContent("Following");
      await vi.advanceTimersByTimeAsync(3100);
      await waitFor(() => expect(getRollout).toHaveBeenCalledTimes(2));
    } finally {
      vi.useRealTimers();
    }
  });

  // A failed steps read does not turn a revision's run into an act run.
  it("PocRolloutPage_StepsUnread_StillShowsTheRevisionsStepper", async () => {
    getRollout.mockResolvedValue(rollout());
    fetchSteps.mockRejectedValue(new Error("offline"));
    render(<PocRolloutPage pocId={4} runId="r-7" />);

    expect(await screen.findByTestId("poc-rollout-chain")).toBeInTheDocument();
    expect(screen.queryByTestId("poc-rollout-act")).not.toBeInTheDocument();
  });

  it("PocRolloutPage_StillFollowing_ShowsNoUrl_AndACommitWithoutUrlAsItsSha", async () => {
    getRollout.mockResolvedValue(rollout({ rolloutState: null, url: null, gitopsCommitUrl: null, rolloutAt: null }));
    fetchSteps.mockResolvedValue([...STEPS.slice(0, 6), step(6, "PocRolloutFollowCommand", "running")]);
    render(<PocRolloutPage pocId={4} runId="r-7" />);

    expect(await screen.findByTestId("poc-rollout-state")).toHaveTextContent("Following");
    expect(screen.queryByTestId("poc-rollout-url")).not.toBeInTheDocument();
    const commit = screen.getByTestId("poc-rollout-chain-gitops-commit");
    expect(commit.tagName).toBe("SPAN");
    expect(commit).toHaveTextContent("2222222");
    expect(screen.getByTestId("poc-rollout-chain-rollout")).toHaveAttribute("data-look", "running");
    expect(screen.getByTestId("poc-rollout-chain-rollout")).toHaveTextContent("The cluster is starting the new version.");
  });

  // 2026-12-02-d5ff: committed without Argo CD following it — no failure; refused is said, and an answered address is linked.
  it("PocRolloutPage_Refused_SaysSoAndLinksTheAddressThatAnswered", async () => {
    getRollout.mockResolvedValue(rollout({ rolloutState: "refused", url: "http://todo.poc.example.internal" }));
    fetchSteps.mockResolvedValue(STEPS);
    render(<PocRolloutPage pocId={4} runId="r-7" />);

    expect(await screen.findByTestId("poc-rollout-state")).toHaveTextContent("Argo CD refused");
    expect(screen.getByTestId("poc-rollout-sub")).toHaveTextContent("Argo CD refused to show the rollout");
    expect(screen.getByTestId("poc-rollout-url")).toHaveAttribute("href", "http://todo.poc.example.internal");
    expect(screen.getByTestId("poc-rollout")).toHaveAttribute("data-rollout", "refused");
  });

  it("PocRolloutPage_Unfollowed_IsNeutral", async () => {
    getRollout.mockResolvedValue(rollout({ rolloutState: "unfollowed", url: null }));
    fetchSteps.mockResolvedValue(STEPS);
    render(<PocRolloutPage pocId={4} runId="r-7" />);

    expect(await screen.findByTestId("poc-rollout-state")).toHaveTextContent("Not followed");
    expect(screen.getByTestId("poc-rollout-sub")).toHaveTextContent("Argo CD is not connected");
    expect(screen.queryByTestId("poc-rollout-url")).not.toBeInTheDocument();
  });

  it("PocRolloutPage_NotFound_SaysSo", async () => {
    getRollout.mockResolvedValue(null);
    render(<PocRolloutPage pocId={4} runId="r-x" />);

    await waitFor(() => expect(screen.getByTestId("poc-rollout-missing")).toHaveTextContent("does not exist"));
    expect(fetchSteps).not.toHaveBeenCalled();
  });

  it("rolloutEnded_IsTrueOnceSettledOrAStepFailed_FalseWhileAStepRuns", () => {
    expect(rolloutEnded(rollout(), STEPS)).toBe(true);
    const following = rollout({ rolloutState: null });
    expect(rolloutEnded(following, [step(0, "PocIntakeCommand"), step(1, "PocCodeScanCommand", "running")])).toBe(false);
    expect(rolloutEnded(following, [step(0, "PocIntakeCommand", "failed"), step(1, "PocCodeScanCommand", null, true)])).toBe(true);
    expect(rolloutEnded(following, [])).toBe(false);
    expect(rolloutEnded(following, null)).toBe(false);
    // 2026-12-02-d593: an act run's answer carries the current revision's settled state; its own steps decide.
    expect(rolloutEnded(rollout({ pipeline: "poc-apply" }), [step(0, "PocActCommand"), step(1, "GitOpsCommitCommand", "running")])).toBe(false);
    expect(rolloutEnded(rollout({ pipeline: "poc-apply" }), [step(0, "PocActCommand"), step(1, "GitOpsCommitCommand")])).toBe(true);
  });
});

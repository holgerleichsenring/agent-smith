import { act, fireEvent, render, renderHook, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import type { PocActRun, PocDetail, PocRevisionRow } from "@/lib/pocsApi";
import type { RunStepRow } from "@/lib/runStepsApi";
import { PocDetailPage } from "../PocDetailPage";
import { ACT_DONE_SHOWN_MS } from "../PocActLive";
import { useActProgress } from "../useActProgress";

// 2026-12-02-8d8d: a cluster act shows its run at once and live in the cluster card — pending until the page read lists
// the run, its own steps with their times and the running step's sentence, the other acts waiting; once done it stays
// open for a moment and folds to one line; failed it stays open in red with the reason and Retry, in place of the
// page's failure line.

const getDetail = vi.fn();
const getRevisions = vi.fn();
const postAct = vi.fn();
const fetchSteps = vi.fn();

vi.mock("@/lib/pocsApi", () => ({
  getPocDetail: (...args: unknown[]) => getDetail(...args),
  getPocRevisions: (...args: unknown[]) => getRevisions(...args),
  postPocAct: (...args: unknown[]) => postAct(...args),
  getPocVariables: () => Promise.resolve({ variables: [] }),
  putPocVariables: vi.fn(),
  postPocReminderSeen: () => Promise.resolve(undefined),
  postPocExtend: vi.fn(),
  getPocImage: () => Promise.resolve(null),
  putPocImage: vi.fn(),
  putPocTitle: vi.fn(),
  putPocAddress: vi.fn(),
  checkPocAddress: vi.fn(),
  deletePocImage: vi.fn(),
  retryPocRevision: vi.fn(),
}));
vi.mock("@/lib/runStepsApi", () => ({ fetchRunSteps: (...args: unknown[]) => fetchSteps(...args) }));

function detail(over: Partial<PocDetail> = {}): PocDetail {
  return {
    id: 4, name: "todo", title: "todo", address: "todo", project: "poc-ann", target: "main", host: "todo.poc.example.internal",
    url: "https://todo.poc.example.internal", state: "ready", ownerName: "Ann", lastRunId: "r-9",
    desired: { replicas: 1, revision: 3, imageDigest: null, readinessPath: null },
    deletePending: false, mayAct: true, acts: { stop: true, start: false, rollback: true, apply: true, delete: true, remove: true },
    readinessPathMaxChars: 200, audit: [], ...over,
  };
}

function actRun(over: Partial<PocActRun> = {}): PocActRun {
  return {
    runId: "r-20", act: "apply", actor: null, byYou: false, startedAt: new Date(Date.now() - 12_000).toISOString(), finishedAt: null,
    outcome: "running", reason: null, expiry: false, ...over,
  };
}

function step(stepIndex: number, commandName: string, status: string | null, durationSeconds: number | null = null, stepClass = "milestone"): RunStepRow {
  return {
    stepIndex, stepName: commandName, displayName: null, commandName, stepClass, planned: status === null, status, durationSeconds,
    resultMessage: null, llmCalls: null, costUsd: null, sandboxCommands: null, subAgents: null,
  };
}

const STEPS = [
  step(0, "LoadCatalog", "completed", 1, "internal"), step(1, "PocAct", "completed", 2), step(2, "SealPocVariables", "completed", 1),
  step(3, "GitOpsCommit", "completed", 9), step(4, "PocRolloutFollow", "running"),
];

// 2026-12-02-29a3c: a revision's poc-deploy run, building.
const DEPLOY_STEPS = [
  step(0, "PocIntake", "completed", 2), step(1, "PocCodeScan", "completed", 12), step(2, "PocSourceCommit", "completed", 3),
  step(3, "PocPipelineBuild", "running"),
];

function revisionRow(number: number, over: Partial<PocRevisionRow> = {}): PocRevisionRow {
  return {
    number, state: "built", digest: null, rolloutState: "healthy", rolloutAt: null, runId: `r-${number}`, commitSha: null,
    mayRollBack: false, current: false, ...over,
  };
}

beforeEach(() => {
  for (const mock of [getDetail, getRevisions, postAct, fetchSteps]) mock.mockReset();
  getDetail.mockResolvedValue(detail());
  getRevisions.mockResolvedValue({ revisions: [] });
  fetchSteps.mockResolvedValue(STEPS);
});

async function shown() {
  render(<PocDetailPage pocId={4} />);
  return screen.findByTestId("poc-detail");
}

describe("PocActProgress", () => {
  it("Click_ShowsTheActRunningBeforeThePostAnswers_AndTheOthersWait", async () => {
    postAct.mockReturnValue(new Promise(() => undefined));
    await shown();
    fireEvent.click(screen.getByTestId("poc-detail-act-apply"));

    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "pending");
    expect(screen.getByTestId("poc-act-live-head")).toHaveTextContent("Applying the current settings");
    for (const act of ["stop", "start", "apply"]) expect(screen.getByTestId(`poc-detail-act-${act}`)).toBeDisabled();
    expect(screen.getByTestId("poc-detail-act-apply-help")).toHaveTextContent("Running now.");
    expect(screen.getByTestId("poc-detail-act-stop-help")).toHaveTextContent("Waits until Apply is done.");
  });

  it("Click_StaysPendingUntilTheReadListsTheRun", async () => {
    // 2026-12-02-765fa: until the read after the POST answers; a read that answers without the run drops it (below).
    let answer: (value: PocDetail) => void = () => undefined;
    postAct.mockResolvedValue({ pocId: 4, act: "stop", runId: "r-20" });
    getDetail.mockResolvedValueOnce(detail()).mockReturnValueOnce(new Promise<PocDetail>((resolve) => { answer = resolve; }));
    await shown();
    fireEvent.click(screen.getByTestId("poc-detail-act-stop"));

    await waitFor(() => expect(getDetail).toHaveBeenCalledTimes(2));
    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "pending");
    expect(screen.getByTestId("poc-detail-act-stop")).toBeDisabled();
    expect(postAct).toHaveBeenCalledWith(4, "stop", {});
    expect(screen.queryByTestId("poc-detail-acted")).not.toBeInTheDocument();

    answer(detail({ liveRunId: "r-20", lastRunId: "r-20", actRuns: [actRun({ act: "stop" })] }));
    await waitFor(() => expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "running"));
  });

  it("ARefusedAct_DropsThePendingState_AndSaysWhy", async () => {
    postAct.mockRejectedValue(new ApiResponseError("/api/pocs/4/acts/apply", 409, "HTTP 409", "run r-3 of todo is still running"));
    await shown();
    fireEvent.click(screen.getByTestId("poc-detail-act-apply"));

    expect(await screen.findByTestId("poc-detail-refusal")).toHaveTextContent("run r-3 of todo is still running");
    expect(screen.queryByTestId("poc-act-live")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-act-apply")).toBeEnabled();
  });

  it("ARunningAct_ShowsItsOwnSteps_TheirTimes_AndTheRunningSentence", async () => {
    getDetail.mockResolvedValue(detail({ liveRunId: "r-20", lastRunId: "r-20", actRuns: [actRun()] }));
    await shown();

    const steps = await screen.findByTestId("poc-act-live-steps");
    expect(fetchSteps).toHaveBeenCalledWith("r-20", expect.anything(), 4);
    expect(steps.querySelectorAll("li")).toHaveLength(4);
    expect(screen.getByTestId("poc-act-step-3-GitOpsCommit")).toHaveTextContent("Deployment commit");
    expect(screen.getByTestId("poc-act-step-3-GitOpsCommit")).toHaveTextContent("9 s");
    expect(screen.getByTestId("poc-act-step-4-PocRolloutFollow")).toHaveTextContent("The cluster is carrying it out…");
    expect(screen.getByTestId("poc-act-live-meta")).toHaveTextContent(/started 1\d s ago/);
    expect(screen.getByTestId("poc-act-live-run")).toHaveAttribute("href", "/pocs/4/rollouts/r-20");
    expect(screen.getByTestId("poc-detail-act-stop-help")).toHaveTextContent("Waits until Apply is done.");
  });

  it("AnotherRun_KeepsTheActsWaiting", async () => {
    getDetail.mockResolvedValue(detail({ liveRunId: "r-9" }));
    await shown();
    for (const act of ["stop", "apply"]) expect(screen.getByTestId(`poc-detail-act-${act}`)).toBeDisabled();
    expect(screen.getByTestId("poc-detail-act-apply-help")).toHaveTextContent("Waits until the PoC's current run is done.");
  });

  it("AWatchedAct_ShowsWhatItTook_ThenFoldsToOneLine", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      let reads = 0;
      getDetail.mockImplementation(() => {
        reads += 1;
        if (reads === 1) return Promise.resolve(detail({ liveRunId: "r-20", lastRunId: "r-20", actRuns: [actRun()] }));
        const finishedAt = new Date().toISOString();
        const startedAt = new Date(Date.now() - 48_000).toISOString();
        return Promise.resolve(detail({ lastRunId: "r-20", actRuns: [actRun({ outcome: "done", startedAt, finishedAt })] }));
      });
      fetchSteps.mockResolvedValueOnce(STEPS).mockResolvedValue(STEPS.map((row) => ({ ...row, status: "completed", durationSeconds: 3 })));
      await shown();
      await screen.findByTestId("poc-act-live-steps");

      await vi.advanceTimersByTimeAsync(3100);

      await waitFor(() => expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "done"));
      expect(screen.getByTestId("poc-act-live-head")).toHaveTextContent("Applied");
      expect(screen.getByTestId("poc-act-live-meta")).toHaveTextContent("took 48 s");
      await waitFor(() => expect(screen.getByTestId("poc-act-step-4-PocRolloutFollow")).toHaveAttribute("data-look", "done"));
      expect(screen.getByTestId("poc-detail-act-apply")).toBeEnabled();

      await vi.advanceTimersByTimeAsync(ACT_DONE_SHOWN_MS + 2000);

      await waitFor(() => expect(screen.queryByTestId("poc-act-live")).not.toBeInTheDocument());
      expect(screen.getByTestId("poc-act-line")).toHaveTextContent("Applied");
    } finally {
      vi.useRealTimers();
    }
  });

  it("AFinishedActOnPageLoad_IsOneLineAtOnce", async () => {
    getDetail.mockResolvedValue(detail({
      actRuns: [actRun({ act: "stop", outcome: "done", finishedAt: new Date(Date.now() - 120_000).toISOString() })],
    }));
    await shown();
    expect(screen.getByTestId("poc-act-line")).toHaveTextContent("Stopped 2m ago");
    expect(screen.queryByTestId("poc-act-live")).not.toBeInTheDocument();
    expect(fetchSteps).not.toHaveBeenCalled();
  });

  // 2026-12-02-765fa: a failed read keeps the page and its pending act; the page reads again and shows the run.
  it("TheReadAfterThePost_FailsOnce_TheNextReadShowsTheRunRunning", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      postAct.mockResolvedValue({ pocId: 4, act: "apply", runId: "r-20" });
      getDetail.mockResolvedValueOnce(detail()).mockRejectedValueOnce(new Error("HTTP 502"))
        .mockResolvedValue(detail({ liveRunId: "r-20", lastRunId: "r-20", actRuns: [actRun()] }));
      await shown();
      fireEvent.click(screen.getByTestId("poc-detail-act-apply"));

      expect(await screen.findByTestId("poc-detail-stale")).toHaveTextContent("Could not refresh: HTTP 502. Trying again.");
      expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "pending");

      await vi.advanceTimersByTimeAsync(3100);

      await waitFor(() => expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "running"));
      expect(screen.queryByTestId("poc-detail-stale")).not.toBeInTheDocument();
    } finally {
      vi.useRealTimers();
    }
  });

  it("AnOlderRead_AnsweringAfterANewerOne_DoesNotOverwriteIt", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      let answerOld: (value: PocDetail) => void = () => undefined;
      postAct.mockResolvedValue({ pocId: 4, act: "stop", runId: "r-20" });
      getDetail.mockResolvedValueOnce(detail())
        .mockReturnValueOnce(new Promise<PocDetail>((resolve) => { answerOld = resolve; }))
        .mockResolvedValue(detail({ liveRunId: "r-20", lastRunId: "r-20", actRuns: [actRun({ act: "stop" })] }));
      await shown();
      fireEvent.click(screen.getByTestId("poc-detail-act-stop"));
      await waitFor(() => expect(getDetail).toHaveBeenCalledTimes(2));

      await vi.advanceTimersByTimeAsync(3100);
      await waitFor(() => expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "running"));
      answerOld(detail());
      await vi.advanceTimersByTimeAsync(10);

      expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "running");
      expect(screen.getByTestId("poc-detail-act-stop")).toBeDisabled();
    } finally {
      vi.useRealTimers();
    }
  });

  it("AFailedFirstRead_StillShowsTheFailurePage", async () => {
    getDetail.mockRejectedValue(new Error("HTTP 502"));
    render(<PocDetailPage pocId={4} />);
    expect(await screen.findByTestId("poc-detail-failed")).toHaveTextContent("HTTP 502");
  });

  it("APendingRun_ThatAReadNeitherListsNorNamesLive_IsDropped", async () => {
    postAct.mockResolvedValue({ pocId: 4, act: "apply", runId: "r-20" });
    await shown();
    fireEvent.click(screen.getByTestId("poc-detail-act-apply"));

    await waitFor(() => expect(getDetail).toHaveBeenCalledTimes(2));
    await waitFor(() => expect(screen.queryByTestId("poc-act-live")).not.toBeInTheDocument());
    expect(screen.getByTestId("poc-detail-act-apply")).toBeEnabled();
  });

  it("AReadStartedBeforeTheRunIdArrived_NeverDropsThePendingAct", () => {
    let started = 2;
    const { result, rerender } = renderHook(({ poc, request }) => useActProgress(poc, request, () => started),
      { initialProps: { poc: detail(), request: 1 } });
    act(() => result.current.begin("apply"));
    act(() => result.current.queued("r-20"));

    rerender({ poc: detail(), request: 2 });
    expect(result.current.card).toMatchObject({ kind: "pending", act: "apply" });

    started = 3;
    rerender({ poc: detail(), request: 3 });
    expect(result.current.card?.kind).not.toBe("pending");
  });

  it("ASignInRefusal_EndsTheRetries", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      postAct.mockResolvedValue({ pocId: 4, act: "apply", runId: "r-20" });
      getDetail.mockResolvedValueOnce(detail())
        .mockRejectedValue(new ApiResponseError("/api/pocs/4", 401, "HTTP 401", "you are signed out"));
      await shown();
      fireEvent.click(screen.getByTestId("poc-detail-act-apply"));
      await screen.findByTestId("poc-detail-stale");
      const calls = getDetail.mock.calls.length;

      await vi.advanceTimersByTimeAsync(9500);

      expect(getDetail.mock.calls.length).toBeLessThanOrEqual(calls + 1);
    } finally {
      vi.useRealTimers();
    }
  });

  // 2026-12-02-29a3c: a new revision on its way shows under the header on every section, in the same card as an act: its
  // ten stages read from its run's steps, the running one's sentence, and its story on the revision's page.
  it("ARevisionOnItsWay_ShowsUnderTheHeaderOnEverySection_WithItsStagesAndItsStory", async () => {
    getDetail.mockResolvedValue(detail({ liveRunId: "r-4", lastRunId: "r-4" }));
    getRevisions.mockResolvedValue({ revisions: [
      revisionRow(4, { runId: "r-4", state: "validated", rolloutState: null }), revisionRow(3, { current: true }),
    ] });
    fetchSteps.mockResolvedValue(DEPLOY_STEPS);
    const view = render(<PocDetailPage pocId={4} section="overview" />);
    await screen.findByTestId("poc-detail");

    const card = await screen.findByTestId("poc-revision-live");
    expect(screen.getByTestId("poc-revision-live-head")).toHaveTextContent("Revision r4 is on its way");
    expect(screen.getByTestId("poc-revision-live-story")).toHaveAttribute("href", "/pocs/4/revisions/4");
    await waitFor(() => expect(screen.getByTestId("poc-revision-live-stage-build")).toHaveAttribute("data-look", "running"));
    expect(card.querySelectorAll(".poc-act-bar i")).toHaveLength(10);
    expect(screen.getByTestId("poc-revision-live-stage-codeScan")).toHaveAttribute("data-look", "done");
    expect(screen.getByTestId("poc-revision-live-stage-codeScan")).toHaveTextContent("12 s");
    expect(fetchSteps).toHaveBeenCalledWith("r-4", expect.anything(), 4);
    expect(screen.getByTestId("poc-detail-act-stop")).toBeDisabled();

    view.rerender(<PocDetailPage pocId={4} section="general" />);
    expect(screen.getByTestId("poc-revision-live")).toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-header").compareDocumentPosition(screen.getByTestId("poc-revision-live")) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("ARevisionOnItsWay_GoesOnceItsRunIsNoLongerLive", async () => {
    getDetail.mockResolvedValue(detail({ liveRunId: null, lastRunId: "r-4" }));
    getRevisions.mockResolvedValue({ revisions: [revisionRow(4, { runId: "r-4" })] });
    await shown();
    expect(screen.queryByTestId("poc-revision-live")).not.toBeInTheDocument();
  });

  it("AnActUnderWay_HoldsTheCard_BeforeARevisionOnItsWay", async () => {
    getDetail.mockResolvedValue(detail({ liveRunId: "r-4", lastRunId: "r-20", actRuns: [actRun({ runId: "r-20", act: "stop" })] }));
    getRevisions.mockResolvedValue({ revisions: [revisionRow(4, { runId: "r-4", state: "validated", rolloutState: null })] });
    await shown();
    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "running");
    expect(screen.queryByTestId("poc-revision-live")).not.toBeInTheDocument();
  });

  it("ALiveRunOfNoRevision_ShowsNoRevisionCard", async () => {
    getDetail.mockResolvedValue(detail({ liveRunId: "r-77", lastRunId: "r-77" }));
    getRevisions.mockResolvedValue({ revisions: [revisionRow(4, { runId: "r-4" })] });
    await shown();
    expect(screen.queryByTestId("poc-revision-live")).not.toBeInTheDocument();
  });

  it("useActProgress_NamesTheRevisionWhoseRunIsLive_ActsKeepTheirCard", () => {
    const rows = [revisionRow(4, { runId: "r-4" }), revisionRow(3, { runId: "r-3" })];
    const { result } = renderHook(() => useActProgress(detail({ liveRunId: "r-4" }), 1, () => 1, rows));
    expect(result.current.revision?.number).toBe(4);
    expect(result.current.card).toBeNull();
    expect(result.current.otherRun).toBe(true);
    act(() => result.current.begin("apply"));
    expect(result.current.card?.kind).toBe("pending");
  });

  it("AFailedAct_StaysOpenInRed_WithTheReason_AndRetryPostsItAgain", async () => {
    postAct.mockResolvedValue({ pocId: 4, act: "apply", runId: "r-21" });
    getDetail.mockResolvedValue(detail({
      lastRunId: "r-20", state: "failed",
      lastFailure: { runId: "r-20", pipeline: "poc-apply", sentence: "Argo CD refused the sync", at: "2026-12-02T10:00:00Z" },
      actRuns: [actRun({ outcome: "failed", finishedAt: new Date().toISOString(), reason: "Argo CD refused the sync" })],
    }));
    await shown();

    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "failed");
    expect(screen.getByTestId("poc-act-live-head")).toHaveTextContent("Apply didn't go through");
    expect(screen.getByTestId("poc-act-live-reason")).toHaveTextContent("Argo CD refused the sync");
    expect(screen.queryByTestId("poc-detail-failure")).not.toBeInTheDocument();
    fireEvent.click(screen.getByTestId("poc-act-live-retry"));
    await waitFor(() => expect(postAct).toHaveBeenCalledWith(4, "apply", {}));
  });
});

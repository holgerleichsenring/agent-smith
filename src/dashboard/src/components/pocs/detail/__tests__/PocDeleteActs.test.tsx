import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PocActRun, PocDetail, PocRevisionRow } from "@/lib/pocsApi";
import { PocDetailPage } from "../PocDetailPage";
import type { PocSection } from "@/lib/pocRevisionPath";

// 2026-12-02-765fb: the two deletes — Delete deployment and Delete PoC, each with its own title confirmation — the page of
// a PoC that is not deployed (when and by whom, its newest deployed revision again, no stop, start or apply), and the page
// after Delete PoC ran: a 404 read says the PoC was deleted and links the list.
// 2026-12-02-7754: Delete PoC is followed like every act — its card, every act and both danger rows waiting, the row saying
// it runs; once its run deleted the PoC the page goes to the list with a notice; a failed remove stays retryable.

const getDetail = vi.fn();
const getRevisions = vi.fn();
const postAct = vi.fn();

vi.mock("@/lib/pocsApi", () => ({
  getPocDetail: (...args: unknown[]) => getDetail(...args),
  getPocRevisions: (...args: unknown[]) => getRevisions(...args),
  postPocAct: (...args: unknown[]) => postAct(...args),
  getPocVariables: vi.fn().mockResolvedValue({ variables: [] }),
  putPocVariables: vi.fn(),
  postPocReminderSeen: vi.fn().mockResolvedValue(undefined),
  postPocExtend: vi.fn(),
  getPocImage: vi.fn(),
  putPocImage: vi.fn(),
  putPocTitle: vi.fn(),
  putPocAddress: vi.fn(),
  checkPocAddress: vi.fn(),
  deletePocImage: vi.fn(),
  retryPocRevision: vi.fn(),
}));
vi.mock("@/lib/runStepsApi", () => ({ fetchRunSteps: vi.fn().mockResolvedValue([]) }));
const replace = vi.fn();
vi.mock("next/navigation", async (original) => ({
  ...(await original<typeof import("next/navigation")>()),
  useRouter: () => ({ replace, push: vi.fn(), refresh: vi.fn(), back: vi.fn(), forward: vi.fn(), prefetch: vi.fn() }),
}));

const DIGEST = "sha256:" + "4b1e".repeat(16);

function detail(over: Partial<PocDetail> = {}): PocDetail {
  return {
    id: 4, name: "4-todo", title: "Todo", address: "todo", project: "poc-ann", target: "main", host: "todo.poc.example.internal",
    url: "https://todo.poc.example.internal", state: "ready", ownerName: "Ann", lastRunId: "r-9",
    desired: { replicas: 1, revision: 3, imageDigest: DIGEST, readinessPath: "/health" },
    deletePending: false, mayAct: true,
    acts: { stop: true, start: false, rollback: true, apply: true, delete: true, remove: true },
    readinessPathMaxChars: 200,
    audit: [{ at: "2026-11-23T10:00:00Z", actor: "Ann", act: "imported", reason: null, runId: "r-1" }],
    ...over,
  };
}

function revision(number: number, over: Partial<PocRevisionRow> = {}): PocRevisionRow {
  return {
    number, state: "built", digest: DIGEST, rolloutState: "healthy", rolloutAt: "2026-11-23T10:05:00Z", runId: `r-${number}`,
    commitSha: "1111111aaaaaaa", mayRollBack: false, current: false, ...over,
  };
}

const UNDEPLOYED = detail({
  state: "undeployed", desired: { replicas: 1, revision: null, imageDigest: null, readinessPath: "/health" },
  acts: { stop: false, start: false, rollback: true, apply: false, delete: false, remove: true },
  audit: [
    { at: "2026-11-23T10:00:00Z", actor: "Ann", act: "imported", reason: null, runId: "r-1" },
    { at: "2026-12-02T12:49:00Z", actor: "Holger L.", act: "deleted", reason: null, runId: "r-5" },
  ],
});

function actRun(over: Partial<PocActRun> = {}): PocActRun {
  return {
    runId: "r-40", act: "remove", actor: null, byYou: true, startedAt: new Date(Date.now() - 5_000).toISOString(), finishedAt: null,
    outcome: "running", reason: null, expiry: false, ...over,
  };
}

const REMOVING = detail({ liveRunId: "r-40", lastRunId: "r-40", actRuns: [actRun()] });

beforeEach(() => {
  for (const mock of [getDetail, getRevisions, postAct, replace]) mock.mockReset();
  getDetail.mockResolvedValue(detail());
  getRevisions.mockResolvedValue({ revisions: [revision(3, { current: true }), revision(2, { mayRollBack: true })] });
});

// 2026-12-02-765fd: the page renders the part its address names; a test names the section it looks at (2026-12-02-29a3a),
// and switchTo moves to another one on the same mounted page, as a click in the section nav does.
let view: ReturnType<typeof render> | null = null;

async function shown(section: PocSection = "overview") {
  view = render(<PocDetailPage pocId={4} section={section} />);
  return screen.findByTestId("poc-detail");
}

function switchTo(section: PocSection) {
  view!.rerender(<PocDetailPage pocId={4} section={section} />);
}

function confirmWith(title: string) {
  fireEvent.change(screen.getByTestId("poc-detail-delete-name"), { target: { value: title } });
  fireEvent.click(screen.getByTestId("poc-detail-delete-confirm"));
}

describe("PocDeleteActs", () => {
  it("DangerZone_TwoRows_EachOpensItsOwnConfirmation", async () => {
    await shown("danger");
    fireEvent.click(screen.getByTestId("poc-detail-act-remove"));

    const dialog = screen.getByTestId("poc-detail-delete-dialog");
    expect(dialog).toHaveAttribute("data-act", "remove");
    expect(dialog).toHaveTextContent("Delete Todo for good");
    expect(screen.getByTestId("poc-detail-danger-remove")).toContainElement(dialog);
    expect(screen.getByTestId("poc-detail-act-delete")).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("poc-detail-delete-cancel"));
    fireEvent.click(screen.getByTestId("poc-detail-act-delete"));
    expect(screen.getByTestId("poc-detail-delete-dialog")).toHaveAttribute("data-act", "delete");
    expect(screen.getByTestId("poc-detail-delete-dialog")).toHaveTextContent("Delete the deployment of Todo");
    expect(screen.getByTestId("poc-detail-act-remove")).toBeInTheDocument();
  });

  it("Undeployed_ShowsWhenAndByWhom_AndOffersOnlyTheRedeploy", async () => {
    getDetail.mockResolvedValue(UNDEPLOYED);
    postAct.mockResolvedValue({ pocId: 4, act: "rollback", runId: "r-30" });
    await shown();

    expect(screen.getByTestId("poc-detail-state")).toHaveTextContent("Not deployed");
    const banner = screen.getByTestId("poc-detail-undeployed");
    expect(banner).toHaveTextContent("The deployment was deleted on");
    expect(banner).toHaveTextContent("by Holger L.");
    expect(banner).toHaveTextContent("Revisions, variables and history are kept.");
    for (const act of ["stop", "start", "apply"]) expect(screen.queryByTestId(`poc-detail-act-${act}`)).not.toBeInTheDocument();
    switchTo("danger");
    expect(screen.queryByTestId("poc-detail-danger-delete")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-act-remove")).toBeEnabled();
    fireEvent.click(screen.getByTestId("poc-detail-redeploy"));
    expect(screen.getByTestId("poc-detail-redeploy")).toHaveTextContent("Deploy revision 2 again");
    await waitFor(() => expect(postAct).toHaveBeenCalledWith(4, "rollback", { revision: 2 }));
  });

  it("Undeployed_WithoutADeployedRevision_OffersOnlyDeletePoc", async () => {
    getDetail.mockResolvedValue(UNDEPLOYED);
    getRevisions.mockResolvedValue({ revisions: [revision(1, { rolloutState: null, state: "blocked" })] });
    await shown("danger");

    expect(screen.queryByTestId("poc-detail-redeploy")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-undeployed-none")).toHaveTextContent("No revision of it was ever deployed.");
    expect(screen.getByTestId("poc-detail-act-remove")).toBeEnabled();
  });

  it("DeletePoc_Confirmed_ShowsItsRunCard_AndEveryActWaits", async () => {
    postAct.mockResolvedValue({ pocId: 4, act: "remove", runId: "r-40" });
    getDetail.mockResolvedValueOnce(detail()).mockResolvedValue(REMOVING);
    await shown("danger");
    fireEvent.click(screen.getByTestId("poc-detail-act-remove"));
    confirmWith("Todo");

    await waitFor(() => expect(postAct).toHaveBeenCalledWith(4, "remove", { confirmName: "Todo" }));
    expect(await screen.findByTestId("poc-act-live-head")).toHaveTextContent("Deleting the PoC");
    await waitFor(() => expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "running"));
    expect(screen.getByTestId("poc-detail-act-remove")).toBeDisabled();
    expect(screen.getByTestId("poc-detail-act-delete")).toBeDisabled();
    expect(screen.getByTestId("poc-detail-danger-remove-line")).toHaveTextContent("Running now");
    expect(screen.getByTestId("poc-detail-danger-delete-line")).toHaveTextContent("Waits until Delete PoC is done.");
    switchTo("overview");
    for (const act of ["stop", "apply"]) {
      expect(screen.getByTestId(`poc-detail-act-${act}`)).toBeDisabled();
      expect(screen.getByTestId(`poc-detail-act-${act}-help`)).toHaveTextContent("Waits until Delete PoC is done.");
    }
  });

  it("DeletePoc_TheRunDeletedIt_GoesToTheListWithANotice", async () => {
    postAct.mockResolvedValue({ pocId: 4, act: "remove", runId: "r-40" });
    getDetail.mockResolvedValueOnce(detail()).mockResolvedValueOnce(REMOVING).mockResolvedValue(null);
    await shown("danger");
    fireEvent.click(screen.getByTestId("poc-detail-act-remove"));
    confirmWith("Todo");

    await waitFor(() => expect(replace).toHaveBeenCalledWith("/pocs?deleted=Todo"), { timeout: 5000 });
  });

  it("DeletePoc_Failed_ShowsWhy_AndOffersItAgainInTheDangerZone", async () => {
    getDetail.mockResolvedValue(detail({
      deletePending: true, desired: { replicas: 1, revision: null, imageDigest: null, readinessPath: "/health" },
      acts: { stop: false, start: false, rollback: false, apply: false, delete: true, remove: true }, lastRunId: "r-40",
      lastFailure: { runId: "r-40", pipeline: "poc-remove", sentence: "Argo CD timed out", at: new Date().toISOString() },
      actRuns: [actRun({ outcome: "failed", finishedAt: new Date().toISOString(), reason: "Argo CD timed out" })],
    }));
    await shown();

    expect(screen.getByTestId("poc-act-live-head")).toHaveTextContent("Deleting the PoC didn't go through");
    expect(screen.getByTestId("poc-act-live-reason")).toHaveTextContent("Argo CD timed out");
    expect(screen.getByTestId("poc-detail-desired-revision")).toHaveTextContent("The deployment's delete is pending");
    const again = screen.getByTestId("poc-act-live-retry-remove");
    expect(again).toHaveAttribute("href", "/pocs/4/danger");
    fireEvent.click(again);
    switchTo("danger");
    const dialog = screen.getByTestId("poc-detail-delete-dialog");
    expect(dialog).toHaveAttribute("data-act", "remove");
    expect(screen.getByTestId("poc-detail-danger-remove")).toContainElement(dialog);
    expect(screen.getByTestId("poc-detail-act-delete")).toBeEnabled();
  });

  it("DangerZone_WaitsWhileAStopRuns", async () => {
    getDetail.mockResolvedValue(detail({ liveRunId: "r-50", lastRunId: "r-50", actRuns: [actRun({ runId: "r-50", act: "stop" })] }));
    await shown("danger");

    expect(screen.getByTestId("poc-detail-act-remove")).toBeDisabled();
    expect(screen.getByTestId("poc-detail-act-delete")).toBeDisabled();
    expect(screen.getByTestId("poc-detail-danger-remove-line")).toHaveTextContent("Waits until Stop is done.");
  });

  it("NotFound_WithoutADeletePoc_KeepsTheNotFoundSentence", async () => {
    getDetail.mockResolvedValue(null);
    render(<PocDetailPage pocId={4} />);
    expect(await screen.findByTestId("poc-detail-missing")).toHaveTextContent("does not exist");
    expect(screen.queryByTestId("poc-detail-removed")).not.toBeInTheDocument();
  });
});

import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import type { PocDetail, PocTransfer } from "@/lib/pocsApi";
import { TransferCard } from "../TransferCard";
import { TransferredMark } from "../TransferredMark";

// 2026-12-01-bfd2b: the hand-over card shows only to an admin; its dialog lists the projects, asks for the repo only
// when there are several, posts project, repo and note, links the conversation after the 202, shows a refusal as said,
// and names an earlier hand-over. The transferred mark shows to everyone, the conversation link only when the detail
// carries it.

const getTargets = vi.fn();
const postTransfer = vi.fn();

vi.mock("@/lib/pocsApi", () => ({
  getPocTransferTargets: (...args: unknown[]) => getTargets(...args),
  postPocTransfer: (...args: unknown[]) => postTransfer(...args),
}));

const TRANSFER: PocTransfer = {
  project: "shop", by: "Admin", at: "2026-11-30T10:00:00Z", repo: "product", branch: "poc-transfer/todo", sessionId: "s-1", dialogId: "d-1",
};

function detail(over: Partial<PocDetail> = {}): PocDetail {
  return {
    id: 4, name: "todo", title: "Todo", address: "todo", project: "poc-ann", target: "main", host: null, url: null, state: "ready",
    ownerName: "Ann", lastRunId: null, desired: { replicas: 1, revision: 2, imageDigest: null, readinessPath: null },
    deletePending: false, mayAct: false, acts: { stop: false, start: false, rollback: false, apply: false, delete: false, remove: false },
    readinessPathMaxChars: 200, audit: [], mayTransfer: true, transfers: [], ...over,
  };
}

beforeEach(() => {
  getTargets.mockReset();
  postTransfer.mockReset();
  getTargets.mockResolvedValue({
    branch: "poc-transfer/todo", folder: "poc/todo",
    projects: [{ project: "shop", repos: ["product"] }, { project: "duo", repos: ["api", "web"] }],
  });
});

async function opened(poc = detail(), onDone = vi.fn()) {
  render(<TransferCard poc={poc} onDone={onDone} />);
  fireEvent.click(screen.getByTestId("poc-transfer-open"));
  await screen.findByTestId("poc-transfer-project");
  return onDone;
}

describe("TransferCard", () => {
  it("TransferCard_WithoutMayTransfer_ShowsNothing", () => {
    render(<TransferCard poc={detail({ mayTransfer: false })} onDone={vi.fn()} />);
    expect(screen.queryByTestId("poc-transfer-card")).not.toBeInTheDocument();
  });

  it("TransferDialog_AProjectWithOneRepo_SaysWhatHappens_AndPostsProjectRepoAndNote", async () => {
    postTransfer.mockResolvedValue({
      pocId: 4, runId: "run-1", sessionId: "s-9", dialogId: "d-9", project: "shop", repo: "product", branch: "poc-transfer/todo",
      folder: "poc/todo", notes: [],
    });
    const onDone = await opened();

    fireEvent.change(screen.getByTestId("poc-transfer-project"), { target: { value: "shop" } });
    expect(screen.queryByTestId("poc-transfer-repo")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-transfer-summary")).toHaveTextContent("poc/todo/ on the branch poc-transfer/todo in product");
    fireEvent.change(screen.getByTestId("poc-transfer-note"), { target: { value: " Keep the charts. " } });
    fireEvent.click(screen.getByTestId("poc-transfer-confirm"));

    const link = await screen.findByTestId("poc-transfer-conversation");
    expect(postTransfer).toHaveBeenCalledWith(4, { project: "shop", repo: "product", note: "Keep the charts." });
    expect(link).toHaveAttribute("href", "/spec-dialog?open=s-9&on=d-9");
    expect(onDone).toHaveBeenCalled();
  });

  it("TransferDialog_AProjectWithSeveralRepos_WaitsForTheRepo", async () => {
    await opened();

    fireEvent.change(screen.getByTestId("poc-transfer-project"), { target: { value: "duo" } });
    expect(screen.getByTestId("poc-transfer-confirm")).toBeDisabled();
    fireEvent.change(screen.getByTestId("poc-transfer-repo"), { target: { value: "web" } });

    expect(screen.getByTestId("poc-transfer-confirm")).toBeEnabled();
    expect(screen.getByTestId("poc-transfer-summary")).toHaveTextContent("in web");
  });

  it("TransferDialog_ARefusal_ShowsTheServersSentence", async () => {
    postTransfer.mockRejectedValue(new ApiResponseError("/api/pocs/4/transfer", 409, "Conflict", "'Todo' is deleted; there is nothing to hand over."));
    await opened();

    fireEvent.change(screen.getByTestId("poc-transfer-project"), { target: { value: "shop" } });
    fireEvent.click(screen.getByTestId("poc-transfer-confirm"));

    await waitFor(() => expect(screen.getByTestId("poc-transfer-refusal")).toHaveTextContent("is deleted"));
  });

  it("TransferDialog_AnEarlierHandOver_IsNamedFirst", async () => {
    await opened(detail({ transfers: [TRANSFER] }));

    expect(screen.getByTestId("poc-transfer-already")).toHaveTextContent("Already handed over to shop on 30 November 2026");
  });
});

describe("TransferredMark", () => {
  it("TransferredMark_ForTheConversationsOwner_LinksIt", () => {
    render(<TransferredMark poc={detail({ transfers: [TRANSFER] })} />);
    expect(screen.getByTestId("poc-transferred")).toHaveTextContent("Handed over to shop by Admin on 30 November 2026");
    expect(screen.getByTestId("poc-transferred-conversation")).toHaveAttribute("href", "/spec-dialog?open=s-1&on=d-1");
  });

  it("TransferredMark_ForAMaker_ShowsNoLink", () => {
    render(<TransferredMark poc={detail({ mayTransfer: false, transfers: [{ ...TRANSFER, sessionId: null, dialogId: null }] })} />);
    expect(screen.getByTestId("poc-transferred")).toHaveTextContent("Handed over to shop");
    expect(screen.queryByTestId("poc-transferred-conversation")).not.toBeInTheDocument();
  });
});

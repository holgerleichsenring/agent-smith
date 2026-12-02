import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import { chooseLanguage } from "@/lib/i18n/language";
import type { PocDetail, PocLifetime, PocRevisionRow, PocVariableView } from "@/lib/pocsApi";
import { PocDetailPage } from "../PocDetailPage";
import type { PocSection } from "@/lib/pocRevisionPath";
import { variablesChange } from "../PocDetailVariables";
import { shortDigest } from "../DesiredState";
import { readinessHints } from "../ReadinessSetting";
import { pocDate } from "../../pocDate";

// 2026-11-23-c81ed: the PoC detail page enables only the acts the server's answer admits, asks for the name before a
// delete, links each revision's Rollout page with Roll back only where the answer allows it, mounts the variables
// table, and posts apply with the readiness probe chosen.

const getDetail = vi.fn();
const getRevisions = vi.fn();
const postAct = vi.fn();
const getVariables = vi.fn();
const putVariables = vi.fn();
const postSeen = vi.fn();
const postExtend = vi.fn();

vi.mock("@/lib/pocsApi", () => ({
  getPocDetail: (...args: unknown[]) => getDetail(...args),
  getPocRevisions: (...args: unknown[]) => getRevisions(...args),
  postPocAct: (...args: unknown[]) => postAct(...args),
  getPocVariables: (...args: unknown[]) => getVariables(...args),
  putPocVariables: (...args: unknown[]) => putVariables(...args),
  postPocReminderSeen: (...args: unknown[]) => postSeen(...args),
  postPocExtend: (...args: unknown[]) => postExtend(...args),
  getPocImage: (...args: unknown[]) => getImage(...args),
  putPocImage: (...args: unknown[]) => putImage(...args),
  putPocTitle: (...args: unknown[]) => putTitle(...args),
  putPocAddress: (...args: unknown[]) => putAddress(...args),
  checkPocAddress: (...args: unknown[]) => checkAddress(...args),
  deletePocImage: (...args: unknown[]) => deleteImage(...args),
  retryPocRevision: (...args: unknown[]) => retry(...args),
}));
const getImage = vi.fn();
const putImage = vi.fn();
const deleteImage = vi.fn();
const putTitle = vi.fn();
const putAddress = vi.fn();
const checkAddress = vi.fn();
const retry = vi.fn();

const fetchSteps = vi.fn();
vi.mock("@/lib/runStepsApi", () => ({ fetchRunSteps: (...args: unknown[]) => fetchSteps(...args) }));

const DIGEST = "sha256:" + "4b1e".repeat(16);

function detail(over: Partial<PocDetail> = {}): PocDetail {
  return {
    id: 4, name: "todo", title: "todo", address: "todo", project: "poc-ann", target: "main", host: "todo.poc.example.internal",
    url: "https://todo.poc.example.internal", state: "ready", ownerName: "Ann", lastRunId: "r-9",
    desired: { replicas: 1, revision: 3, imageDigest: DIGEST, readinessPath: "/health" },
    deletePending: false, mayAct: true,
    acts: { stop: true, start: false, rollback: true, apply: true, delete: true, remove: true },
    readinessPathMaxChars: 200,
    audit: [
      { at: "2026-11-23T10:00:00Z", actor: "Ann", act: "imported", reason: null, runId: "r-1" },
      { at: "2026-11-23T11:00:00Z", actor: "Ann", act: "stopped", reason: null, runId: null },
    ],
    ...over,
  };
}

function revision(number: number, over: Partial<PocRevisionRow> = {}): PocRevisionRow {
  return {
    number, state: "built", digest: DIGEST, rolloutState: "healthy", rolloutAt: "2026-11-23T10:05:00Z", runId: `r-${number}`,
    commitSha: "1111111aaaaaaa", mayRollBack: false, current: false, ...over,
  };
}

const REVISIONS = [
  revision(3, { current: true }),
  revision(2, { mayRollBack: true }),
  revision(1, { rolloutState: "failed", runId: null }),
];

beforeEach(() => {
  for (const mock of [getDetail, getRevisions, postAct, getVariables, putVariables, postSeen, postExtend, fetchSteps, getImage, putImage, deleteImage, putTitle, putAddress, checkAddress, retry]) mock.mockReset();
  fetchSteps.mockResolvedValue([]);
  postSeen.mockResolvedValue(undefined);
  getDetail.mockResolvedValue(detail());
  getRevisions.mockResolvedValue({ revisions: REVISIONS });
  getVariables.mockResolvedValue({ variables: [] });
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

describe("PocDetailPage", () => {
  it("PocDetailPage_Header_ShowsNameUrlStateAndDesiredState", async () => {
    await shown();
    expect(screen.getByTestId("poc-detail-header")).toHaveTextContent("todo");
    expect(screen.getByTestId("poc-detail-url")).toHaveAttribute("href", "https://todo.poc.example.internal");
    expect(screen.getByTestId("poc-detail-state")).toHaveTextContent("Ready");
    expect(screen.queryByTestId("poc-detail-delete-pending")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-desired-replicas")).toHaveTextContent("1");
    expect(screen.getByTestId("poc-detail-desired-revision")).toHaveTextContent("r3");
    expect(screen.getByTestId("poc-detail-desired-digest")).toHaveTextContent(shortDigest(DIGEST));
  });

  // 2026-12-01-bfd2b: the hand-over card in the rail for an admin; the mark under the header for everyone.
  it("PocDetailPage_HandOver_CardOnlyForAnAdmin_MarkForEveryone", async () => {
    const transfers = [{ project: "shop", by: "Admin", at: "2026-11-30T10:00:00Z", repo: "product", branch: "poc-transfer/todo", sessionId: null, dialogId: null }];
    getDetail.mockResolvedValue(detail({ mayTransfer: false, transfers }));
    await shown();
    expect(screen.queryByTestId("poc-transfer-card")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-transferred")).toHaveTextContent("Handed over to shop by Admin");
  });

  it("PocDetailPage_HandOver_AnAdminSeesTheCard", async () => {
    getDetail.mockResolvedValue(detail({ mayTransfer: true }));
    await shown("people");
    expect(screen.getByTestId("poc-transfer-card")).toBeInTheDocument();
    expect(screen.queryByTestId("poc-transferred")).not.toBeInTheDocument();
  });

  // 2026-12-02-d5ff: Argo CD refused to show the rollout — an amber note with the fix, no failure alert, the neutral state word.
  it("PocDetailPage_ArgoRefused_ShowsAWarningWithTheFix_NotAFailure", async () => {
    getDetail.mockResolvedValue(detail({ state: "deployed" }));
    getRevisions.mockResolvedValue({ revisions: [revision(3, { current: true, rolloutState: "refused" }), ...REVISIONS.slice(1)] });
    await shown();
    const note = screen.getByTestId("poc-detail-argo-refused");
    expect(note).toHaveAttribute("role", "status");
    expect(note).toHaveTextContent("Argo CD refused to show the rollout");
    expect(note).toHaveTextContent("may not be running");
    expect(note).toHaveTextContent("root application");
    expect(screen.getByTestId("poc-detail-argo-refused-steps")).toHaveAttribute("href", expect.stringContaining("r-3"));
    expect(screen.queryByTestId("poc-detail-failure")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-state")).toHaveTextContent("Deployed, not followed");
  });

  it("PocDetailPage_ArgoRefused_AddressAnswered_SaysTheAppRuns", async () => {
    getRevisions.mockResolvedValue({ revisions: [revision(3, { current: true, rolloutState: "refused", liveUrl: "http://todo.poc.example.internal" })] });
    await shown();
    expect(screen.getByTestId("poc-detail-argo-refused")).toHaveTextContent("the app answered at its address, so it runs");
  });

  it("PocDetailPage_NotConnected_ShowsNoWarning", async () => {
    getRevisions.mockResolvedValue({ revisions: [revision(3, { current: true, rolloutState: "unfollowed" })] });
    await shown();
    expect(screen.queryByTestId("poc-detail-argo-refused")).not.toBeInTheDocument();
  });

  it("PocDetailPage_DeletePending_ShowsTheBadge", async () => {
    getDetail.mockResolvedValue(detail({ deletePending: true }));
    await shown();
    expect(screen.getByTestId("poc-detail-delete-pending")).toHaveTextContent("Delete pending");
  });

  // 2026-12-01-b518b: an import whose run failed reads failed and says the run's sentence as an alert.
  it("PocDetailPage_LastFailure_ShowsTheSentenceAsAnAlert", async () => {
    getDetail.mockResolvedValue(detail({
      state: "failed", lastFailure: { runId: "r-9", pipeline: "poc-deploy", sentence: "Cloning failed", at: "2026-12-01T10:00:00Z" },
    }));
    await shown();
    expect(screen.getByTestId("poc-detail-state")).toHaveTextContent("Failed");
    expect(screen.getByRole("alert")).toHaveTextContent("The last run failed: Cloning failed");
    expect(screen.getByTestId("poc-detail-failure-steps")).toHaveAttribute("href", "/pocs/4/rollouts/r-9");
    expect(screen.queryByTestId("poc-detail-failure-retry")).not.toBeInTheDocument();
  });

  // 2026-12-01-7adeb: the server names the revision Retry starts again — offered in the alert and on that revision.
  it("PocDetailPage_RetryRevision_OffersRetryInTheAlertAndOnTheRevision_AndPostsIt", async () => {
    getDetail.mockResolvedValue(detail({
      state: "failed", retryRevision: 3,
      lastFailure: { runId: "r-3", pipeline: "poc-deploy", sentence: "Build failed", at: "2026-12-01T10:00:00Z" },
    }));
    retry.mockResolvedValue({ pocId: 4, revision: 3, runId: "r-30" });
    await shown("deployments");
    expect(screen.getByTestId("poc-detail-revision-3-retry")).toBeInTheDocument();
    expect(screen.queryByTestId("poc-detail-revision-2-retry")).not.toBeInTheDocument();

    fireEvent.click(screen.getByTestId("poc-detail-failure-retry"));

    await waitFor(() => expect(retry).toHaveBeenCalledWith(4, 3));
    expect(await screen.findByTestId("poc-detail-retried-run")).toHaveAttribute("href", "/pocs/4/rollouts/r-30");
    await waitFor(() => expect(getDetail).toHaveBeenCalledTimes(2));
  });

  // 2026-12-01-b518c: the header shows the app icon without a picture; who may act gives one, the page reads itself again.
  // 2026-12-01-e317: small icon buttons on the picture — without one a "+" opens the file chooser.
  it("PocDetailPage_Picture_IconWithoutOne_AndAnOwnerAddsOne", async () => {
    putImage.mockResolvedValue({ imageVersion: "v1" });
    await shown("general");
    expect(within(screen.getByTestId("poc-settings-image-box")).getByTestId("poc-picture-4")).toHaveAttribute("data-picture", "icon");
    expect(screen.queryByTestId("poc-image-remove")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-image-choose")).not.toBeInTheDocument();
    const fileInput = screen.getByTestId("poc-image-file") as HTMLInputElement;
    const click = vi.spyOn(fileInput, "click");
    const add = screen.getByRole("button", { name: "Add picture" });
    expect(add).toHaveAttribute("title", "Add picture");
    expect(add).toHaveTextContent("");
    fireEvent.click(add);
    expect(click).toHaveBeenCalled();
    const file = new File([new Uint8Array([0x89, 0x50])], "pic.png", { type: "image/png" });
    fireEvent.change(screen.getByTestId("poc-image-file"), { target: { files: [file] } });
    await waitFor(() => expect(putImage).toHaveBeenCalledWith(4, file));
    await waitFor(() => expect(getDetail).toHaveBeenCalledTimes(2));
  });

  // 2026-12-01-e317: with one, a pencil opens the chooser and a bin removes it after a small confirm.
  it("PocDetailPage_Picture_WithOne_PencilReplaces_BinRemovesAfterConfirm", async () => {
    getDetail.mockResolvedValue(detail({ imageVersion: "v1" }));
    getImage.mockResolvedValue(new Blob([new Uint8Array([1])], { type: "image/png" }));
    deleteImage.mockResolvedValue(undefined);
    await shown("general");
    expect(screen.queryByTestId("poc-image-add")).not.toBeInTheDocument();
    const click = vi.spyOn(screen.getByTestId("poc-image-file") as HTMLInputElement, "click");
    fireEvent.click(screen.getByRole("button", { name: "Replace picture" }));
    expect(click).toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Remove picture" }));
    expect(deleteImage).not.toHaveBeenCalled();
    expect(screen.getByTestId("poc-image-remove-confirm")).toHaveTextContent("Remove the picture?");
    fireEvent.click(screen.getByTestId("poc-image-remove-no"));
    expect(screen.queryByTestId("poc-image-remove-confirm")).not.toBeInTheDocument();

    fireEvent.click(screen.getByTestId("poc-image-remove"));
    fireEvent.click(screen.getByTestId("poc-image-remove-yes"));
    await waitFor(() => expect(deleteImage).toHaveBeenCalledWith(4));
    await waitFor(() => expect(screen.queryByTestId("poc-image-remove-confirm")).not.toBeInTheDocument());
  });

  it("PocDetailPage_MayNotAct_OffersNoPictureSetting_NoPencils", async () => {
    getDetail.mockResolvedValue(detail({ mayAct: false, imageVersion: "v1" }));
    getImage.mockResolvedValue(new Blob([new Uint8Array([1])], { type: "image/png" }));
    await shown("general");
    expect(screen.queryByTestId("poc-image-setting")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-naming-edit-title")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-naming-edit-address")).not.toBeInTheDocument();
    await waitFor(() => expect(getImage).toHaveBeenCalledWith(4, "v1"));
  });

  // 2026-12-01-e317: nothing to edit and nothing to delete while a delete is pending.
  it("PocDetailPage_DeletePending_NoEditsNoDangerZone", async () => {
    getDetail.mockResolvedValue(detail({ deletePending: true }));
    await shown("general");
    expect(screen.queryByTestId("poc-image-setting")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-naming-edit-title")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-naming-edit-address")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-detail-danger")).not.toBeInTheDocument();
    expect(screen.queryByTestId("section-nav-item-Danger zone")).not.toBeInTheDocument();
  });

  // 2026-12-01-7adea: who may act on a live PoC uploads its next version through the import bound to it.
  // 2026-12-01-e317: it is the page's one primary button.
  it("PocDetailPage_NewVersion_LinksTheBoundImport_OnlyForWhoMayAct", async () => {
    await shown();
    const upload = screen.getByTestId("poc-detail-new-version");
    expect(upload).toHaveAttribute("href", "/pocs/import?poc=4");
    expect(upload).toHaveClass("btn", "primary");
    expect(screen.getByTestId("poc-detail-header").querySelectorAll(".btn.primary")).toHaveLength(1);
  });

  it("PocDetailPage_NewVersion_AbsentWithoutActOrWhileADeleteIsPending", async () => {
    getDetail.mockResolvedValue(detail({ mayAct: false }));
    const { unmount } = render(<PocDetailPage pocId={4} />);
    await screen.findByTestId("poc-detail");
    expect(screen.queryByTestId("poc-detail-new-version")).not.toBeInTheDocument();
    unmount();
    getDetail.mockResolvedValue(detail({ deletePending: true }));
    await shown();
    expect(screen.queryByTestId("poc-detail-new-version")).not.toBeInTheDocument();
  });

  // 2026-12-01-b518d: the header names the title, shows the key with its (i), and who may act renames and moves it.
  it("PocDetailPage_Naming_TitleKey_RenameAndMove", async () => {
    getDetail.mockResolvedValue(detail({ name: "4-todo", title: "To-do", address: "todo" }));
    putTitle.mockResolvedValue(undefined);
    putAddress.mockResolvedValue({ address: "todo-2", host: "todo-2.poc.example.internal", applyRunId: "r-10" });
    checkAddress.mockResolvedValue({ available: true, reason: null, host: "todo-2.poc.example.internal" });
    await shown("general");
    expect(screen.getByTestId("poc-detail-title")).toHaveTextContent("To-do");
    expect(screen.getByTestId("poc-detail-key")).toHaveTextContent("4-todo");
    expect(screen.queryByTestId("poc-naming")).not.toBeInTheDocument();

    // 2026-12-01-e317: small pencils beside the title and the address open the editors (2026-12-02-765fd: on Settings).
    const rename = screen.getByRole("button", { name: "Rename" });
    expect(rename).toHaveAttribute("title", "Rename");
    expect(screen.getByTestId("poc-settings-naming-box")).toContainElement(screen.getByRole("button", { name: "Change address" }));
    expect(screen.getByTestId("poc-detail-header")).not.toContainElement(rename);
    fireEvent.click(rename);
    fireEvent.change(screen.getByTestId("poc-naming-title"), { target: { value: "Rota" } });
    fireEvent.click(screen.getByTestId("poc-naming-save"));
    await waitFor(() => expect(putTitle).toHaveBeenCalledWith(4, "Rota"));

    fireEvent.click(await screen.findByTestId("poc-naming-edit-address"));
    fireEvent.change(screen.getByTestId("poc-naming-address"), { target: { value: "todo-2" } });
    await waitFor(() => expect(screen.getByTestId("poc-naming-address-host")).toHaveTextContent("todo-2.poc.example.internal"));
    fireEvent.click(screen.getByTestId("poc-naming-save"));
    await waitFor(() => expect(putAddress).toHaveBeenCalledWith(4, "todo-2"));
  });

  it("PocDetailPage_404_ShowsNotFound", async () => {
    getDetail.mockResolvedValue(null);
    getRevisions.mockResolvedValue(null);
    render(<PocDetailPage pocId={4} />);
    expect(await screen.findByTestId("poc-detail-missing")).toHaveTextContent("does not exist");
  });

  it("PocDetailPage_EnablesOnlyTheActsTheAnswerAdmits", async () => {
    await shown();
    expect(screen.getByTestId("poc-detail-act-stop")).toBeEnabled();
    expect(screen.getByTestId("poc-detail-act-start")).toBeDisabled();
    expect(screen.getByTestId("poc-detail-act-apply")).toBeEnabled();
    switchTo("danger");
    expect(screen.getByTestId("poc-detail-act-delete")).toBeEnabled();
  });

  // 2026-12-01-e317: the cluster acts say what they do; Delete lives only in the danger zone. 2026-12-02-765fb: two rows.
  it("PocDetailPage_ClusterActsExplained_DeleteOnlyInTheDangerZone", async () => {
    await shown();
    const acts = screen.getByTestId("poc-detail-acts");
    expect(acts).toHaveTextContent("In the cluster");
    expect(screen.getByTestId("poc-detail-act-stop-help")).toHaveTextContent("0 replicas");
    expect(screen.getByTestId("poc-detail-act-start-help")).toHaveTextContent("Brings a stopped PoC back.");
    expect(screen.getByTestId("poc-detail-act-apply-help")).toHaveTextContent("Commits the current settings again.");
    expect(screen.queryByTestId("poc-detail-act-delete")).not.toBeInTheDocument();
    switchTo("danger");
    const zone = screen.getByTestId("poc-detail-danger");
    expect(screen.getByTestId("poc-detail-danger-delete")).toHaveTextContent("Delete the deployment");
    expect(screen.getByTestId("poc-detail-danger-delete")).toHaveTextContent("keeps its revisions, variables, history, name and address");
    expect(screen.getByTestId("poc-detail-danger-remove")).toHaveTextContent("Delete this PoC");
    expect(screen.getByTestId("poc-detail-danger-remove")).toHaveTextContent("This can't be undone.");
    expect(zone).toContainElement(screen.getByTestId("poc-detail-act-delete"));
    expect(zone).toContainElement(screen.getByTestId("poc-detail-act-remove"));
    expect(screen.getByTestId("poc-detail-act-delete")).toHaveClass("btn", "danger");
    expect(screen.getByTestId("poc-detail-act-delete")).toHaveTextContent("Delete deployment…");
    expect(screen.getByTestId("poc-detail-act-remove")).toHaveTextContent("Delete PoC…");
  });

  it("PocDetailPage_MayNotAct_EverythingDisabled", async () => {
    getDetail.mockResolvedValue(detail({
      mayAct: false, acts: { stop: false, start: false, rollback: false, apply: false, delete: false, remove: false },
    }));
    await shown();
    for (const act of ["stop", "start", "apply"]) expect(screen.getByTestId(`poc-detail-act-${act}`)).toBeDisabled();
    switchTo("deployments");
    expect(screen.queryByTestId("poc-detail-revision-2-rollback")).not.toBeInTheDocument();
    switchTo("danger");
    expect(screen.queryByTestId("poc-detail-danger")).not.toBeInTheDocument();
    switchTo("readiness");
    expect(screen.getByTestId("poc-detail-readiness-save")).toBeDisabled();
  });

  // 2026-12-02-8d8d: the cluster card follows the run and links its Rollout page; the started notice is a delete's only.
  it("PocDetailPage_Stop_PostsTheAct_LinksTheRolloutAndReadsAgain", async () => {
    postAct.mockResolvedValue({ pocId: 4, act: "stop", runId: "r-20" });
    getDetail.mockResolvedValueOnce(detail()).mockResolvedValue(detail({
      liveRunId: "r-20", lastRunId: "r-20",
      actRuns: [{ runId: "r-20", act: "stop", actor: null, byYou: false, startedAt: new Date().toISOString(), finishedAt: null, outcome: "running", reason: null, expiry: false }],
    }));
    await shown();
    fireEvent.click(screen.getByTestId("poc-detail-act-stop"));

    expect(await screen.findByTestId("poc-act-live-run")).toHaveAttribute("href", "/pocs/4/rollouts/r-20");
    expect(screen.queryByTestId("poc-detail-acted")).not.toBeInTheDocument();
    expect(postAct).toHaveBeenCalledWith(4, "stop", {});
    await waitFor(() => expect(getDetail).toHaveBeenCalledTimes(2));
    expect(getRevisions).toHaveBeenCalledTimes(2);
  });

  it("PocDetailPage_ActRefused_ShowsTheServersSentence", async () => {
    postAct.mockRejectedValue(new ApiResponseError("/api/pocs/4/acts/stop", 409, "HTTP 409", "run r-3 of todo is still running"));
    await shown();
    fireEvent.click(screen.getByTestId("poc-detail-act-stop"));
    expect(await screen.findByTestId("poc-detail-refusal")).toHaveTextContent("run r-3 of todo is still running");
  });

  // 2026-12-02-765fb: a deployment's delete is followed in the cluster card, not by a started notice.
  it("PocDetailPage_Delete_RequiresTypingTheName_AndPostsIt", async () => {
    postAct.mockResolvedValue({ pocId: 4, act: "delete", runId: "r-21" });
    getDetail.mockResolvedValueOnce(detail()).mockResolvedValue(detail({
      liveRunId: "r-21", lastRunId: "r-21",
      actRuns: [{ runId: "r-21", act: "delete", actor: null, byYou: false, startedAt: new Date().toISOString(), finishedAt: null, outcome: "running", reason: null, expiry: false }],
    }));
    await shown("danger");
    fireEvent.click(screen.getByTestId("poc-detail-act-delete"));
    const confirm = screen.getByTestId("poc-detail-delete-confirm");
    expect(confirm).toBeDisabled();

    fireEvent.change(screen.getByTestId("poc-detail-delete-name"), { target: { value: "tod" } });
    expect(confirm).toBeDisabled();
    fireEvent.change(screen.getByTestId("poc-detail-delete-name"), { target: { value: "todo" } });
    expect(confirm).toBeEnabled();
    expect(screen.getByTestId("poc-detail-danger")).toContainElement(screen.getByTestId("poc-detail-delete-dialog"));
    fireEvent.click(confirm);

    await waitFor(() => expect(postAct).toHaveBeenCalledWith(4, "delete", { confirmName: "todo" }));
    expect(await screen.findByTestId("poc-act-live-run")).toHaveAttribute("href", "/pocs/4/rollouts/r-21");
    expect(screen.getByTestId("poc-act-live-head")).toHaveTextContent("Deleting the deployment");
    expect(screen.queryByTestId("poc-detail-acted")).not.toBeInTheDocument();
    await waitFor(() => expect(screen.queryByTestId("poc-detail-delete-dialog")).not.toBeInTheDocument());
  });

  // 2026-12-01-7adec: the dialog asks for the title the header shows, never the technical key.
  it("PocDetailPage_Delete_AsksForTheTitle_NotTheKey", async () => {
    getDetail.mockResolvedValue(detail({ name: "2-weather-app", title: "Weather App" }));
    postAct.mockResolvedValue({ pocId: 4, act: "delete", runId: "r-22" });
    await shown("danger");
    fireEvent.click(screen.getByTestId("poc-detail-act-delete"));
    const confirm = screen.getByTestId("poc-detail-delete-confirm");
    expect(screen.getByTestId("poc-detail-delete-dialog")).toHaveTextContent("Type the title Weather App to confirm");

    fireEvent.change(screen.getByTestId("poc-detail-delete-name"), { target: { value: "2-weather-app" } });
    expect(confirm).toBeDisabled();
    fireEvent.change(screen.getByTestId("poc-detail-delete-name"), { target: { value: "Weather App" } });
    expect(confirm).toBeEnabled();
    fireEvent.click(confirm);

    await waitFor(() => expect(postAct).toHaveBeenCalledWith(4, "delete", { confirmName: "Weather App" }));
  });

  it("PocDetailPage_Revisions_LinkTheRolloutPages_RollBackOnlyWhereAllowed", async () => {
    postAct.mockResolvedValue({ pocId: 4, act: "rollback", runId: "r-22" });
    await shown("deployments");
    expect(screen.getByTestId("poc-detail-revision-3-rollout-link")).toHaveAttribute("href", "/pocs/4/rollouts/r-3");
    expect(screen.getByTestId("poc-detail-revision-2-rollout-link")).toHaveAttribute("href", "/pocs/4/rollouts/r-2");
    expect(screen.queryByTestId("poc-detail-revision-1-rollout-link")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-revision-3-current")).toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-revision-1-rollout")).toHaveTextContent("Failed");
    expect(screen.queryByTestId("poc-detail-revision-3-rollback")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-detail-revision-1-rollback")).not.toBeInTheDocument();

    fireEvent.click(screen.getByTestId("poc-detail-revision-2-rollback"));
    await waitFor(() => expect(postAct).toHaveBeenCalledWith(4, "rollback", { revision: 2 }));
  });

  it("PocDetailPage_RollbackNotAdmitted_HidesRollBack", async () => {
    getDetail.mockResolvedValue(detail({ acts: { stop: true, start: false, rollback: false, apply: true, delete: true, remove: true } }));
    await shown("deployments");
    expect(screen.queryByTestId("poc-detail-revision-2-rollback")).not.toBeInTheDocument();
  });

  it("PocDetailPage_Readiness_PostsApplyWithTcpOrThePath", async () => {
    postAct.mockResolvedValue({ pocId: 4, act: "apply", runId: "r-23" });
    await shown("readiness");
    const save = screen.getByTestId("poc-detail-readiness-save");
    expect(save).toBeDisabled(); // unchanged

    fireEvent.change(screen.getByTestId("poc-detail-readiness-path"), { target: { value: "ready" } });
    expect(screen.getByTestId("poc-detail-readiness-hint")).toHaveTextContent('starts with "/"');
    expect(save).toBeDisabled();
    fireEvent.change(screen.getByTestId("poc-detail-readiness-path"), { target: { value: "/ready" } });
    fireEvent.click(save);
    await waitFor(() => expect(postAct).toHaveBeenCalledWith(4, "apply", { readiness: "/ready" }));

    fireEvent.click(screen.getByTestId("poc-detail-readiness-tcp"));
    await waitFor(() => expect(screen.getByTestId("poc-detail-readiness-save")).toBeEnabled());
    fireEvent.click(screen.getByTestId("poc-detail-readiness-save"));
    await waitFor(() => expect(postAct).toHaveBeenLastCalledWith(4, "apply", { readiness: "tcp" }));
  });

  it("PocDetailPage_Variables_TableMounted_SaveShowsTheApplyRun", async () => {
    getVariables.mockResolvedValue({ variables: [
      { name: "API_KEY", kind: "secret", setBy: "Ann", setAt: "2026-11-23T10:00:00Z", value: null },
      { name: "MODE", kind: "plain", setBy: "Ann", setAt: "2026-11-23T10:00:00Z", value: "demo" },
    ] });
    putVariables.mockResolvedValue({ runId: "r-30", line: "1 set", applyRunId: "r-31", applyNote: null });
    await shown("variables");
    expect(await screen.findByTestId("poc-detail-variables-table")).toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-variables-table-row-1-value")).toHaveValue("demo");
    expect(screen.getByTestId("poc-detail-variables-save")).toBeDisabled();

    fireEvent.change(screen.getByTestId("poc-detail-variables-table-row-1-value"), { target: { value: "live" } });
    fireEvent.click(screen.getByTestId("poc-detail-variables-save"));

    await waitFor(() => expect(putVariables).toHaveBeenCalledWith(4, {
      set: [{ name: "MODE", secret: false, value: "live" }], delete: [],
    }));
    expect(await screen.findByTestId("poc-detail-variables-apply-run")).toHaveAttribute("href", "/jobs/r-31");
  });

  it("PocDetailPage_Variables_ApplyNotQueued_ShowsTheNote", async () => {
    getVariables.mockResolvedValue({ variables: [
      { name: "MODE", kind: "plain", setBy: "Ann", setAt: "2026-11-23T10:00:00Z", value: "demo" },
    ] });
    putVariables.mockResolvedValue({ runId: "r-30", line: "1 deleted", applyRunId: null, applyNote: "a run of todo is live" });
    await shown("variables");
    fireEvent.click(await screen.findByTestId("poc-detail-variables-table-row-0-remove"));
    fireEvent.click(screen.getByTestId("poc-detail-variables-save"));
    expect(await screen.findByTestId("poc-detail-variables-apply-note")).toHaveTextContent("a run of todo is live");
    expect(putVariables).toHaveBeenCalledWith(4, { set: [], delete: ["MODE"] });
  });

  // 2026-12-02-765fa: a save shows its apply in the cluster card at the click, before the PUT awaits the variables run.
  it("PocDetailPage_Variables_SaveShowsTheApplyPendingAtOnce_AnApplyNoteDropsIt", async () => {
    getVariables.mockResolvedValue({ variables: [
      { name: "MODE", kind: "plain", setBy: "Ann", setAt: "2026-11-23T10:00:00Z", value: "demo" },
    ] });
    let answer: (value: unknown) => void = () => undefined;
    putVariables.mockReturnValue(new Promise((resolve) => { answer = resolve; }));
    await shown("variables");
    fireEvent.change(await screen.findByTestId("poc-detail-variables-table-row-0-value"), { target: { value: "live" } });
    fireEvent.click(screen.getByTestId("poc-detail-variables-save"));

    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "pending");
    expect(screen.getByTestId("poc-act-live-head")).toHaveTextContent("Applying the current settings");
    // 765fd: the other settings wait too — readiness lives in its own section (29a3a); the next test reads it.

    answer({ runId: "r-30", line: "1 set", applyRunId: null, applyNote: "a run of todo is live" });
    expect(await screen.findByTestId("poc-detail-variables-apply-note")).toHaveTextContent("a run of todo is live");
    expect(screen.queryByTestId("poc-act-live")).not.toBeInTheDocument();
  });

  // 2026-12-02-765fd: the save's pending apply holds the cluster buttons on Overview too (2026-12-02-29a3a: the Running tab before).
  it("PocDetailPage_Variables_SaveFromVariables_HoldsTheClusterActsOnOverview", async () => {
    getVariables.mockResolvedValue({ variables: [
      { name: "MODE", kind: "plain", setBy: "Ann", setAt: "2026-11-23T10:00:00Z", value: "demo" },
    ] });
    putVariables.mockReturnValue(new Promise(() => undefined));
    await shown("variables");
    fireEvent.change(await screen.findByTestId("poc-detail-variables-table-row-0-value"), { target: { value: "live" } });
    fireEvent.click(screen.getByTestId("poc-detail-variables-save"));

    switchTo("overview");

    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "pending");
    expect(screen.getByTestId("poc-detail-act-stop")).toBeDisabled();
    expect(screen.getByTestId("poc-running-last-act-above")).toHaveTextContent("Under way, see above");
    switchTo("readiness");
    expect(screen.getByTestId("poc-detail-readiness-save")).toBeDisabled();
  });

  it("PocDetailPage_Variables_SaveWithAnApplyRun_StaysPendingUntilAReadListsIt", async () => {
    getVariables.mockResolvedValue({ variables: [
      { name: "MODE", kind: "plain", setBy: "Ann", setAt: "2026-11-23T10:00:00Z", value: "demo" },
    ] });
    putVariables.mockResolvedValue({ runId: "r-30", line: "1 set", applyRunId: "r-31", applyNote: null });
    let listRun: (value: PocDetail) => void = () => undefined;
    getDetail.mockResolvedValueOnce(detail()).mockReturnValueOnce(new Promise<PocDetail>((resolve) => { listRun = resolve; }));
    await shown("variables");
    fireEvent.change(await screen.findByTestId("poc-detail-variables-table-row-0-value"), { target: { value: "live" } });
    fireEvent.click(screen.getByTestId("poc-detail-variables-save"));

    await waitFor(() => expect(getDetail).toHaveBeenCalledTimes(2));
    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "pending");
    listRun(detail({ liveRunId: "r-31", lastRunId: "r-31", actRuns: [{
      runId: "r-31", act: "apply", actor: null, byYou: true, startedAt: new Date().toISOString(), finishedAt: null,
      outcome: "running", reason: null, expiry: false,
    }] }));
    await waitFor(() => expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "running"));
  });

  it("PocDetailPage_Audit_ListsEntriesWithTheirRolloutLinks", async () => {
    await shown("deployments");
    expect(screen.getByTestId("poc-detail-audit-0")).toHaveTextContent("Imported");
    expect(screen.getByTestId("poc-detail-audit-0-run")).toHaveAttribute("href", "/pocs/4/rollouts/r-1");
    expect(screen.getByTestId("poc-detail-audit-1")).toHaveTextContent("Stopped");
    expect(screen.queryByTestId("poc-detail-audit-1-run")).not.toBeInTheDocument();
  });
});

// 2026-11-23-c81ee: the lifetime panel, the reminder banner with its seen post, Extend, and the expired PoC.
function lifetime(over: Partial<PocLifetime> = {}): PocLifetime {
  return {
    expiresAt: "2026-12-07T12:00:00Z", daysLeft: 13, windowOpen: true, expired: false,
    extensions: 1, ownerAllowance: 2, mayExtend: true, ...over,
  };
}

const EXPIRED = lifetime({
  expiresAt: "2026-11-20T12:00:00Z", daysLeft: 0, windowOpen: false, expired: true,
});

describe("PocDetailPage lifetime", () => {
  it("PocDetailPage_ReminderWindow_BannerShowsDaysLeft_AndPostsSeenOnce", async () => {
    getDetail.mockResolvedValue(detail({ lifetime: lifetime() }));
    postAct.mockResolvedValue({ pocId: 4, act: "stop", runId: "r-20" });
    await shown("general");

    expect(screen.getByTestId("poc-detail-banner")).toHaveTextContent("todo expires on 7 December 2026 — 13 days left");
    expect(screen.getByTestId("poc-detail-lifetime-expires")).toHaveTextContent("Expires on 7 December 2026");
    expect(screen.getByTestId("poc-detail-lifetime-days")).toHaveTextContent("13 days left");
    expect(screen.getByTestId("poc-detail-lifetime-extensions")).toHaveTextContent("1 of 2 extensions used");
    await waitFor(() => expect(postSeen).toHaveBeenCalledWith(4));

    // A reread of the same page view does not post again — nor does a switch to another section (2026-12-02-765fd).
    switchTo("overview");
    fireEvent.click(screen.getByTestId("poc-detail-act-stop"));
    await waitFor(() => expect(getDetail).toHaveBeenCalledTimes(2));
    expect(postSeen).toHaveBeenCalledTimes(1);
  });

  it("PocDetailPage_NoWindow_NoBanner_NoSeenPost", async () => {
    getDetail.mockResolvedValue(detail({ lifetime: lifetime({ windowOpen: false, daysLeft: 60 }) }));
    await shown("general");
    expect(screen.queryByTestId("poc-detail-banner")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-lifetime")).toBeInTheDocument();
    expect(postSeen).not.toHaveBeenCalled();
  });

  it("PocDetailPage_German_DatesFollowTheLanguage", async () => {
    chooseLanguage("de");
    getDetail.mockResolvedValue(detail({ lifetime: lifetime() }));
    await shown();
    expect(screen.getByTestId("poc-detail-banner")).toHaveTextContent("todo läuft am 7. Dezember 2026 ab — noch 13 Tage");
  });

  it("PocDetailPage_Extend_CallsTheAct_ShowsTheNewDate_AndReadsAgain", async () => {
    getDetail.mockResolvedValue(detail({ lifetime: lifetime() }));
    postExtend.mockResolvedValue({ pocId: 4, runId: "r-40", expiresAt: "2027-03-07T12:00:00Z", extensions: 2 });
    await shown("general");

    fireEvent.click(screen.getByTestId("poc-detail-lifetime-extend"));

    expect(await screen.findByTestId("poc-detail-extended")).toHaveTextContent("now expires on 7 March 2027");
    expect(postExtend).toHaveBeenCalledWith(4);
    await waitFor(() => expect(getDetail).toHaveBeenCalledTimes(2));
  });

  it("PocDetailPage_ExtendRefused_ShowsTheServersSentence", async () => {
    getDetail.mockResolvedValue(detail({ lifetime: lifetime() }));
    postExtend.mockRejectedValue(new ApiResponseError("/api/pocs/4/acts/extend", 422, "HTTP 422",
      "todo was extended 2 times; pocs.lifetime.max_owner_extensions is 2"));
    await shown();
    fireEvent.click(screen.getByTestId("poc-detail-banner-extend"));
    expect(await screen.findByTestId("poc-detail-refusal")).toHaveTextContent("pocs.lifetime.max_owner_extensions");
    expect(screen.queryByTestId("poc-detail-extended")).not.toBeInTheDocument();
  });

  it("PocDetailPage_MayNotExtend_HidesExtend", async () => {
    getDetail.mockResolvedValue(detail({ lifetime: lifetime({ extensions: 2, mayExtend: false }) }));
    await shown("general");
    expect(screen.queryByTestId("poc-detail-lifetime-extend")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-detail-banner-extend")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-lifetime-extensions")).toHaveTextContent("2 of 2 extensions used");
  });

  it("PocDetailPage_Expired_StartDisabledUntilExtend_BannerSaysTheDeploymentGoes", async () => {
    const stopped = { stop: false, start: false, rollback: false, apply: false, delete: true, remove: true };
    getDetail
      .mockResolvedValueOnce(detail({ state: "stopped", acts: stopped, lifetime: EXPIRED }))
      .mockResolvedValue(detail({
        state: "stopped", acts: { ...stopped, start: true },
        lifetime: lifetime({ expiresAt: "2027-02-18T12:00:00Z", daysLeft: 86, windowOpen: false, extensions: 2 }),
      }));
    postExtend.mockResolvedValue({ pocId: 4, runId: "r-41", expiresAt: "2027-02-18T12:00:00Z", extensions: 2 });
    await shown();

    const banner = screen.getByTestId("poc-detail-banner");
    expect(banner).toHaveAttribute("data-lifetime", "expired");
    expect(banner).toHaveTextContent("todo expired on 20 November 2026");
    expect(screen.getByTestId("poc-detail-banner-why")).toHaveTextContent("Its deployment is deleted at the next lifetime check unless it is extended. The PoC stays.");
    expect(screen.getByTestId("poc-detail-act-start")).toBeDisabled();
    expect(postSeen).not.toHaveBeenCalled();

    fireEvent.click(screen.getByTestId("poc-detail-banner-extend"));

    await waitFor(() => expect(screen.getByTestId("poc-detail-act-start")).toBeEnabled());
    expect(screen.queryByTestId("poc-detail-banner")).not.toBeInTheDocument();
    switchTo("general");
    expect(screen.getByTestId("poc-detail-extended")).toHaveTextContent("18 February 2027");
  });

  it("PocDetailPage_Expired_BannerDeleteOpensTheDeleteDialog", async () => {
    postAct.mockResolvedValue({ pocId: 4, act: "delete", runId: "r-42" });
    getDetail.mockResolvedValue(detail({
      state: "stopped", acts: { stop: false, start: false, rollback: false, apply: false, delete: true, remove: true },
      lifetime: { ...EXPIRED },
    }));
    await shown();
    expect(screen.getByTestId("poc-detail-banner-why")).toHaveTextContent("deleted at the next lifetime check");

    fireEvent.click(screen.getByTestId("poc-detail-banner-delete"));
    expect(screen.getByTestId("poc-detail-banner")).toContainElement(screen.getByTestId("poc-detail-delete-dialog"));
    fireEvent.change(screen.getByTestId("poc-detail-delete-name"), { target: { value: "todo" } });
    fireEvent.click(screen.getByTestId("poc-detail-delete-confirm"));
    await waitFor(() => expect(postAct).toHaveBeenCalledWith(4, "delete", { confirmName: "todo" }));
  });

  // 2026-12-02-765fc: an expired PoC whose deployment is gone asks for an extension before it is deployed again.
  it("PocDetailPage_ExpiredAndNotDeployed_BannerSaysExtendThenDeploy", async () => {
    getDetail.mockResolvedValue(detail({
      state: "undeployed", acts: { stop: false, start: false, rollback: false, apply: false, delete: false, remove: true }, lifetime: EXPIRED,
    }));
    await shown();
    expect(screen.getByTestId("poc-detail-banner-why")).toHaveTextContent("Its deployment was deleted. Extend it, then deploy it again.");
    expect(screen.getByTestId("poc-detail-banner-why")).not.toHaveTextContent("Start is available");
  });

  it("PocDetailPage_Expired_DeleteNotAdmitted_NoBannerDelete", async () => {
    getDetail.mockResolvedValue(detail({
      state: "stopped", acts: { stop: false, start: false, rollback: false, apply: false, delete: false, remove: false }, lifetime: EXPIRED,
    }));
    await shown();
    expect(screen.queryByTestId("poc-detail-banner-delete")).not.toBeInTheDocument();
  });
});

describe("variablesChange", () => {
  const stored: PocVariableView[] = [
    { name: "API_KEY", kind: "secret", setBy: "Ann", setAt: "x", value: null },
    { name: "MODE", kind: "plain", setBy: "Ann", setAt: "x", value: "demo" },
  ];

  it("variablesChange_EmptySecretUnchangedPlain_SendsNothing", () => {
    expect(variablesChange(stored, [
      { name: "API_KEY", secret: true, value: "" }, { name: "MODE", secret: false, value: "demo" },
    ])).toEqual({ set: [], delete: [] });
  });

  it("variablesChange_NewSecretValueAndRemovedName_SetAndDelete", () => {
    expect(variablesChange(stored, [{ name: "API_KEY", secret: true, value: "n3w-secret" }])).toEqual({
      set: [{ name: "API_KEY", secret: true, value: "n3w-secret" }], delete: ["MODE"],
    });
  });

  it("variablesChange_KindChanged_IsSet", () => {
    expect(variablesChange(stored, [
      { name: "API_KEY", secret: true, value: "" }, { name: "MODE", secret: true, value: "secret-mode" },
    ]).set).toEqual([{ name: "MODE", secret: true, value: "secret-mode" }]);
  });
});

describe("readinessHints", () => {
  it("readinessHints_NoSlashOrTooLong_Hints", () => {
    expect(readinessHints("/health", 10)).toEqual([]);
    expect(readinessHints("health", 10)).toEqual(["pocs.detail.readiness.hint.slash"]);
    expect(readinessHints("/" + "a".repeat(10), 10)).toEqual(["pocs.detail.readiness.hint.length"]);
  });
});

describe("shortDigest", () => {
  it("shortDigest_CutsTheHash", () => {
    expect(shortDigest("sha256:" + "a".repeat(64))).toBe("sha256:" + "a".repeat(12) + "…");
    expect(shortDigest("sha256:abc")).toBe("sha256:abc");
  });
});

describe("pocDate", () => {
  it("pocDate_FollowsTheLanguage_AndKeepsAnUnreadableValue", () => {
    expect(pocDate("2026-12-07T12:00:00Z", "en")).toBe("7 December 2026");
    expect(pocDate("2026-12-07T12:00:00Z", "de")).toBe("7. Dezember 2026");
    expect(pocDate("soon", "en")).toBe("soon");
  });

  // 2026-12-01-7cfbc: the revisions are the PoC's story — the newest and the current one open with their ten stages.
  it("PocStory_NewestAndCurrentOpen_OlderOpensOnClickAndReadsItsSteps", async () => {
    await shown("deployments");
    expect(screen.getByTestId("poc-detail-revision-3-chain")).toBeInTheDocument();
    expect(screen.queryByTestId("poc-detail-revision-2-chain")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-revision-3-chain-live-url")).toHaveAttribute("href", "https://todo.poc.example.internal");
    await waitFor(() => expect(fetchSteps).toHaveBeenCalledWith("r-3", expect.anything(), 4));
    expect(fetchSteps).not.toHaveBeenCalledWith("r-2", expect.anything(), 4);

    fireEvent.click(screen.getByTestId("poc-detail-revision-2-toggle"));

    expect(screen.getByTestId("poc-detail-revision-2-chain-live")).toHaveTextContent("Was live until a newer revision took over.");
    await waitFor(() => expect(fetchSteps).toHaveBeenCalledWith("r-2", expect.anything(), 4));
  });

  // 2026-12-01-e317: the read that finds the run ended settles the story too, not only the header and the banner.
  it("PocDetailPage_RunEnded_StoryReadsTheStepsAgain", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      const row = (stepIndex: number, commandName: string, status: string | null) => ({
        stepIndex, stepName: commandName, displayName: null, commandName, planned: status === null, status,
        durationSeconds: null, resultMessage: null, llmCalls: null, costUsd: null, sandboxCommands: null, subAgents: null,
      });
      const building = [row(0, "PocIntake", "completed"), row(1, "PocCodeScan", "completed"),
        row(2, "PocSourceCommit", "completed"), row(3, "PocPipelineBuild", "running")];
      const failed = [...building.slice(0, 3), row(3, "PocPipelineBuild", "failed")];
      fetchSteps.mockResolvedValueOnce(building).mockResolvedValue(failed);
      getDetail.mockResolvedValueOnce(detail({ liveRunId: "r-3" })).mockResolvedValue(detail({
        liveRunId: null, state: "failed",
        lastFailure: { runId: "r-3", pipeline: "poc-deploy", sentence: "Build failed", at: "2026-12-01T10:00:00Z" },
      }));
      await shown("deployments");
      await waitFor(() => expect(screen.getByTestId("poc-detail-revision-3-chain-build")).toHaveAttribute("data-look", "running"));

      await vi.advanceTimersByTimeAsync(3100);

      await waitFor(() => expect(screen.getByTestId("poc-detail-state")).toHaveTextContent("Failed"));
      expect(screen.getByTestId("poc-detail-failure")).toHaveTextContent("Build failed");
      await waitFor(() => expect(screen.getByTestId("poc-detail-revision-3-chain-build")).toHaveAttribute("data-look", "bad"));
      expect(fetchSteps.mock.calls.filter(([id]) => id === "r-3")).toHaveLength(2);
      await vi.advanceTimersByTimeAsync(9000);
      expect(fetchSteps.mock.calls.filter(([id]) => id === "r-3")).toHaveLength(2);
    } finally {
      vi.useRealTimers();
    }
  });

  it("PocDetailPage_LiveRun_ReReadsUntilItEnded", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      getDetail.mockResolvedValueOnce(detail({ liveRunId: "r-3" })).mockResolvedValue(detail({ liveRunId: null }));
      await shown("deployments");
      expect(screen.getByTestId("poc-story-live")).toBeInTheDocument();
      await vi.advanceTimersByTimeAsync(3100);
      await waitFor(() => expect(getDetail).toHaveBeenCalledTimes(2));
      await vi.advanceTimersByTimeAsync(9000);
      expect(getDetail).toHaveBeenCalledTimes(2);
      expect(screen.queryByTestId("poc-story-live")).not.toBeInTheDocument();
    } finally {
      vi.useRealTimers();
    }
  });
});

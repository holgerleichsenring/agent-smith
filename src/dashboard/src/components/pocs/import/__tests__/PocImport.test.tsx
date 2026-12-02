import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import type { PocTarget, PocUpload, PocUploadMatch } from "@/lib/pocsApi";
import { PocImportFlow } from "../PocImport";

// 2026-11-23-933db: the import page — the checks from the upload answer, the proposed name that can be edited, the
// mismatch alert for verdict ask with its three ways on, and Start posting the choice that was made.

const upload = vi.fn();
const importUpload = vi.fn();

const checkAddress = vi.fn();

vi.mock("@/lib/pocsApi", () => ({
  uploadPocZip: (...args: unknown[]) => upload(...args),
  importPocUpload: (...args: unknown[]) => importUpload(...args),
  checkPocAddress: (...args: unknown[]) => checkAddress(...args),
}));

const ONE: PocTarget[] = [{ name: "main", sourceRepo: "github/poc-source", root: "pocs" }];
const TWO: PocTarget[] = [...ONE, { name: "lab", sourceRepo: "github/poc-lab", root: "pocs" }];

function match(over: Partial<PocUploadMatch> = {}): PocUploadMatch {
  return {
    pocId: 7, pocName: "shift-planner", revision: 12, added: 3, changed: 10, removed: 1, unchanged: 200,
    ratioPercent: 6, portChanged: false, entrypointChanged: false, previousPort: 8000, verdict: "same", ...over,
  };
}

function answer(over: Partial<PocUpload> = {}): PocUpload {
  return {
    uploadId: "u-1", fileName: "shift-planner-v4.zip", target: "main", port: 8000, entryCount: 214,
    unpackedBytes: 6 * 1024 * 1024, proposedTitle: "shift-planner-v4", proposedAddress: "shift-planner-v4",
    checks: ["paths", "kinds", "bounds", "forbidden", "dockerfile", "expose"], match: null, ...over,
  };
}

async function drop(targets = ONE) {
  render(<PocImportFlow targets={targets} />);
  fireEvent.change(screen.getByTestId("poc-import-input"), { target: { files: [new File(["zip"], "shift-planner-v4.zip")] } });
  await screen.findByTestId("poc-import-checks");
}

describe("PocImportFlow", () => {
  beforeEach(() => {
    upload.mockReset();
    importUpload.mockReset();
  });

  it("PocImport_Upload_RendersTheChecksFromTheAnswer", async () => {
    upload.mockResolvedValue(answer({ checks: ["paths", "bounds", "expose"] }));
    await drop();

    expect(upload).toHaveBeenCalledWith(expect.any(File), undefined);
    expect(screen.getByTestId("poc-import-file")).toHaveTextContent("shift-planner-v4.zip");
    expect(screen.getByTestId("poc-import-check-paths")).toHaveTextContent("Safe paths");
    expect(screen.getByTestId("poc-import-check-bounds")).toHaveTextContent("214 files, 6.0 MB unpacked");
    expect(screen.getByTestId("poc-import-check-expose")).toHaveTextContent("EXPOSE 8000");
    expect(screen.queryByTestId("poc-import-check-kinds")).not.toBeInTheDocument();
    // 2026-11-30-a950: the steps the run takes today, not a promise of later releases.
    expect(screen.getByTestId("poc-import-next")).toHaveTextContent("scans the code for secrets");
    expect(screen.getByTestId("poc-import-next")).toHaveTextContent("Argo CD rolls it out");
    expect(screen.getByTestId("poc-import-next")).not.toHaveTextContent("later releases");
  });

  // 2026-12-01-b518d: a title and an address, both proposed; the address follows the title until it is edited itself.
  it("PocImport_TitleAndAddress_ShowTheProposal_AndTheAddressFollowsTheTitle", async () => {
    upload.mockResolvedValue(answer());
    await drop();

    expect(screen.queryByTestId("poc-import-app")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-import-title")).toHaveValue("shift-planner-v4");
    expect(screen.getByTestId("poc-import-address")).toHaveValue("shift-planner-v4");
    fireEvent.change(screen.getByTestId("poc-import-title"), { target: { value: "Rota Planner" } });
    expect(screen.getByTestId("poc-import-address")).toHaveValue("rota-planner");
    fireEvent.change(screen.getByTestId("poc-import-address"), { target: { value: "rota" } });
    fireEvent.change(screen.getByTestId("poc-import-title"), { target: { value: "Rota" } });
    expect(screen.getByTestId("poc-import-address")).toHaveValue("rota");
  });

  it("PocImport_ATakenAddress_SaysWhy_AndStartWaits", async () => {
    upload.mockResolvedValue(answer());
    checkAddress.mockResolvedValue({ available: false, reason: "The address 'rota' is taken on target 'main'; choose another.", host: null });
    await drop();

    fireEvent.change(screen.getByTestId("poc-import-address"), { target: { value: "rota" } });

    expect(await screen.findByTestId("poc-import-address-taken")).toHaveTextContent("is taken");
    expect(checkAddress).toHaveBeenCalledWith("main", "rota", undefined, expect.anything());
    expect(screen.getByTestId("poc-import-start")).toBeDisabled();
  });

  it("PocImport_StartNew_PostsTheNameAndTarget_ThenLinksTheRun", async () => {
    upload.mockResolvedValue(answer());
    importUpload.mockResolvedValue({ pocId: 9, revision: 1, runId: "r-42" });
    await drop();
    fireEvent.change(screen.getByTestId("poc-import-title"), { target: { value: "Rota" } });

    fireEvent.click(screen.getByTestId("poc-import-start"));

    await screen.findByTestId("poc-import-started");
    expect(importUpload).toHaveBeenCalledWith("u-1", { choice: "new", target: "main", title: "Rota", address: "rota" });
    expect(screen.getByTestId("poc-import-run")).toHaveAttribute("href", "/jobs/r-42");
    // 2026-12-01-7cfbb: it leads to the PoC. 2026-12-02-29a3c: straight to the revision on its way.
    expect(screen.getByTestId("poc-import-follow")).toHaveAttribute("href", "/pocs/9/revisions/1");
    expect(screen.getByTestId("poc-import-list")).toHaveAttribute("href", "/pocs");
  });

  it("PocImport_StartReplace_PostsThePocId", async () => {
    upload.mockResolvedValue(answer({ match: match() }));
    importUpload.mockResolvedValue({ pocId: 7, revision: 13, runId: "r-43" });
    await drop();

    expect(screen.getByTestId("poc-import-app-replace")).toBeChecked();
    expect(screen.getByTestId("poc-import-compared")).toHaveTextContent("Compared with r12");
    expect(screen.queryByTestId("poc-import-mismatch")).not.toBeInTheDocument();
    fireEvent.click(screen.getByTestId("poc-import-start"));

    await screen.findByTestId("poc-import-started");
    expect(importUpload).toHaveBeenCalledWith("u-1", { choice: "replace", target: "main", pocId: 7 });
  });

  // 2026-12-01-7adea: bound to a PoC (from its page) — the upload names it, no app choice, no title or address, no target
  // asked even with several; Start posts replace with that PoC.
  it("PocImport_BoundToAPoc_UploadsForIt_NoChoiceNoTitle_StartsReplace", async () => {
    upload.mockResolvedValue(answer({ target: "lab", match: match() }));
    importUpload.mockResolvedValue({ pocId: 7, revision: 13, runId: "r-45" });
    render(<PocImportFlow targets={TWO} pocId={7} />);
    expect(screen.queryByTestId("poc-import-target")).not.toBeInTheDocument();
    fireEvent.change(screen.getByTestId("poc-import-input"), { target: { files: [new File(["zip"], "whatever.zip")] } });
    await screen.findByTestId("poc-import-checks");

    expect(upload).toHaveBeenCalledWith(expect.any(File), undefined, 7);
    expect(screen.queryByTestId("poc-import-app")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-import-title")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-import-compared")).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("poc-import-start"));

    await screen.findByTestId("poc-import-started");
    expect(importUpload).toHaveBeenCalledWith("u-1", { choice: "replace", target: "lab", pocId: 7 });
  });

  it("PocImport_BoundToAPoc_VerdictAsk_StillAsks_WithoutImportAsNew", async () => {
    upload.mockResolvedValue(answer({ match: match({ verdict: "ask" }) }));
    render(<PocImportFlow targets={ONE} pocId={7} />);
    fireEvent.change(screen.getByTestId("poc-import-input"), { target: { files: [new File(["zip"], "whatever.zip")] } });
    await screen.findByTestId("poc-import-checks");

    expect(screen.getByTestId("poc-import-mismatch")).toBeInTheDocument();
    expect(screen.getByTestId("poc-import-mismatch-replace")).toBeInTheDocument();
    expect(screen.queryByTestId("poc-import-mismatch-new")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-import-start")).toBeDisabled();
  });

  it("PocImport_VerdictAsk_ShowsTheAlertWithThreeChoices_AndHoldsStart", async () => {
    upload.mockResolvedValue(answer({ match: match({ verdict: "ask", changed: 180, unchanged: 30, portChanged: true, previousPort: 3000 }) }));
    await drop();

    const alert = screen.getByTestId("poc-import-mismatch");
    expect(alert).toHaveTextContent("This doesn't look like shift-planner");
    expect(alert).toHaveTextContent("184 of 214 files differ");
    expect(alert).toHaveTextContent("The port changes from 3000 to 8000.");
    expect(screen.getByTestId("poc-import-mismatch-replace")).toHaveTextContent("Replace shift-planner anyway");
    expect(screen.getByTestId("poc-import-mismatch-new")).toBeInTheDocument();
    expect(screen.getByTestId("poc-import-mismatch-another")).toBeInTheDocument();
    expect(screen.getByTestId("poc-import-start")).toBeDisabled();
  });

  it("PocImport_ReplaceAfterTheAlert_PostsConfirmed", async () => {
    upload.mockResolvedValue(answer({ match: match({ verdict: "ask" }) }));
    importUpload.mockResolvedValue({ pocId: 7, revision: 13, runId: "r-44" });
    await drop();

    fireEvent.click(screen.getByTestId("poc-import-mismatch-replace"));
    expect(screen.queryByTestId("poc-import-mismatch")).not.toBeInTheDocument();
    fireEvent.click(screen.getByTestId("poc-import-start"));

    await screen.findByTestId("poc-import-started");
    expect(importUpload).toHaveBeenCalledWith("u-1", { choice: "replace", target: "main", pocId: 7, confirmed: true });
  });

  it("PocImport_AlertImportAsNew_SwitchesToNew_AndChooseAnother_GoesBackToTheDropZone", async () => {
    upload.mockResolvedValue(answer({ match: match({ verdict: "ask" }) }));
    await drop();

    fireEvent.click(screen.getByTestId("poc-import-mismatch-new"));
    expect(screen.getByTestId("poc-import-app-new")).toBeChecked();
    expect(screen.getByTestId("poc-import-title")).toHaveValue("shift-planner-v4");
    expect(screen.queryByTestId("poc-import-mismatch")).not.toBeInTheDocument();

    fireEvent.click(screen.getByTestId("poc-import-app-replace"));
    fireEvent.click(screen.getByTestId("poc-import-mismatch-another"));
    expect(screen.getByTestId("poc-import-drop")).toBeInTheDocument();
    expect(screen.queryByTestId("poc-import-checks")).not.toBeInTheDocument();
  });

  it("PocImport_Refusal_ShowsTheServersSentenceAsItCame", async () => {
    const sentence = "Line 4 of the Dockerfile uses RUN --mount, which a PoC may not (pocs.archive dockerfile rules).";
    upload.mockRejectedValue(new ApiResponseError("/api/pocs/uploads", 422, "HTTP 422", sentence));
    render(<PocImportFlow targets={ONE} />);
    fireEvent.change(screen.getByTestId("poc-import-input"), { target: { files: [new File(["zip"], "a.zip")] } });

    expect(await screen.findByTestId("poc-import-refusal")).toHaveTextContent(sentence);
    expect(screen.getByTestId("poc-import-drop")).toBeInTheDocument();
  });

  it("PocImport_SeveralTargets_AsksForOneFirst_AndSendsIt", async () => {
    upload.mockResolvedValue(answer({ target: "lab" }));
    importUpload.mockResolvedValue({ pocId: 9, revision: 1, runId: "r-45" });
    render(<PocImportFlow targets={TWO} />);
    expect(screen.getByTestId("poc-import-pick")).toBeDisabled();

    fireEvent.change(screen.getByTestId("poc-import-target"), { target: { value: "lab" } });
    fireEvent.change(screen.getByTestId("poc-import-input"), { target: { files: [new File(["zip"], "a.zip")] } });
    await screen.findByTestId("poc-import-checks");
    expect(upload).toHaveBeenCalledWith(expect.any(File), "lab");

    fireEvent.click(screen.getByTestId("poc-import-start"));
    await waitFor(() => expect(importUpload).toHaveBeenCalledWith("u-1", { choice: "new", target: "lab", title: "shift-planner-v4", address: "shift-planner-v4" }));
  });

  // 2026-11-23-933dg: the variables table — sent with Start, secret values cleared afterwards whether Start was taken or
  // refused, and the note that plain values are committed in plain text.
  it("PocImport_Variables_ArePostedWithStart_AndSecretValuesAreClearedAfterwards", async () => {
    upload.mockResolvedValue(answer());
    importUpload.mockRejectedValueOnce(new ApiResponseError("/api/pocs/uploads/u-1/import", 422, "HTTP 422",
      "Variable 'mode' is not a valid name (^[A-Z_][A-Z0-9_]*$)."));
    await drop();

    expect(screen.getByTestId("poc-variables-note")).toHaveTextContent("plain values are committed in plain text");
    fireEvent.click(screen.getByTestId("poc-variables-add"));
    fireEvent.click(screen.getByTestId("poc-variables-add"));
    fireEvent.change(screen.getByTestId("poc-variables-row-0-name"), { target: { value: "API_KEY" } });
    fireEvent.change(screen.getByTestId("poc-variables-row-0-value"), { target: { value: "s3cr3t-value" } });
    expect(screen.getByTestId("poc-variables-row-0-value")).toHaveAttribute("type", "password");
    fireEvent.change(screen.getByTestId("poc-variables-row-1-name"), { target: { value: "mode" } });
    fireEvent.click(screen.getByTestId("poc-variables-row-1-secret"));
    fireEvent.change(screen.getByTestId("poc-variables-row-1-value"), { target: { value: "demo" } });
    expect(screen.getByTestId("poc-variables-row-1-value")).toHaveAttribute("type", "text");
    expect(screen.getByTestId("poc-variables-row-1-hint")).toHaveTextContent("capital letters");

    fireEvent.click(screen.getByTestId("poc-import-start"));

    expect(await screen.findByTestId("poc-import-refusal")).toHaveTextContent("Variable 'mode' is not a valid name");
    expect(importUpload).toHaveBeenCalledWith("u-1", {
      choice: "new", target: "main", title: "shift-planner-v4", address: "shift-planner-v4",
      variables: [{ name: "API_KEY", secret: true, value: "s3cr3t-value" }, { name: "mode", secret: false, value: "demo" }],
    });
    expect(screen.getByTestId("poc-variables-row-0-value")).toHaveValue("");
    expect(screen.getByTestId("poc-variables-row-1-value")).toHaveValue("demo");

    importUpload.mockResolvedValueOnce({ pocId: 9, revision: 1, runId: "r-46" });
    fireEvent.change(screen.getByTestId("poc-variables-row-0-value"), { target: { value: "an0ther-secret" } });
    fireEvent.change(screen.getByTestId("poc-variables-row-1-name"), { target: { value: "MODE" } });
    fireEvent.click(screen.getByTestId("poc-import-start"));

    await screen.findByTestId("poc-import-started");
    expect(importUpload).toHaveBeenLastCalledWith("u-1", expect.objectContaining({
      variables: [{ name: "API_KEY", secret: true, value: "an0ther-secret" }, { name: "MODE", secret: false, value: "demo" }],
    }));
  });

  it("PocImport_ShortSecretValue_ShowsTheHint_AndARemovedRowIsNotSent", async () => {
    upload.mockResolvedValue(answer());
    importUpload.mockResolvedValue({ pocId: 9, revision: 1, runId: "r-47" });
    await drop();

    fireEvent.click(screen.getByTestId("poc-variables-add"));
    fireEvent.change(screen.getByTestId("poc-variables-row-0-name"), { target: { value: "TOKEN" } });
    fireEvent.change(screen.getByTestId("poc-variables-row-0-value"), { target: { value: "abc" } });
    expect(screen.getByTestId("poc-variables-row-0-hint")).toHaveTextContent("at least 6 characters");
    fireEvent.click(screen.getByTestId("poc-variables-row-0-remove"));
    expect(screen.queryByTestId("poc-variables-row-0")).not.toBeInTheDocument();

    fireEvent.click(screen.getByTestId("poc-import-start"));
    await screen.findByTestId("poc-import-started");
    expect(importUpload).toHaveBeenCalledWith("u-1", { choice: "new", target: "main", title: "shift-planner-v4", address: "shift-planner-v4" });
  });
});

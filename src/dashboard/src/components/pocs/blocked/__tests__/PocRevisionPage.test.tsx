import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import type { PocRevisionView, PocScanFinding } from "@/lib/pocsApi";
import { PocRevisionDetail, PocRevisionPage } from "../PocRevisionPage";
import type { RunStepRow } from "@/lib/runStepsApi";

// 2026-11-23-933dc: a revision's page — the blocking findings with their masked line and fix, the notes, the agent's
// explanation as plain text, the overrule box only when the server says the caller may, and its sentence otherwise.

const getRevision = vi.fn();
const overrule = vi.fn();

const fetchSteps = vi.fn();
vi.mock("@/lib/runStepsApi", () => ({ fetchRunSteps: (...args: unknown[]) => fetchSteps(...args) }));

vi.mock("@/lib/pocsApi", () => ({
  getPocRevision: (...args: unknown[]) => getRevision(...args),
  overrulePocRevision: (...args: unknown[]) => overrule(...args),
}));

function finding(over: Partial<PocScanFinding> = {}): PocScanFinding {
  return {
    id: "osv:GHSA-1|pillow|9.5.0", kind: "vulnerability", ruleId: "osv", file: "requirements.txt", line: 7,
    title: "pillow 9.5.0 has a critical vulnerability", detail: "Arbitrary code execution.", maskedSnippet: null,
    fix: "pillow>=10.2.0", aliases: ["CVE-2023-50447"], ...over,
  };
}

const SECRET = finding({
  id: "sec:abc", kind: "secret", ruleId: "aws-access-key-id", file: "src/config.py", line: 14,
  title: "An AWS access key id is in the code", detail: "", maskedSnippet: 'KEY = "AKIA••••••••••••WXYZ"',
  fix: "Read it from the environment and rotate it.", aliases: [],
});

const NOTE = finding({ id: "note:1", kind: "note", ruleId: "upload-size", title: "Uploads have no size limit", fix: null, aliases: [] });

function view(over: Partial<PocRevisionView> = {}): PocRevisionView {
  return {
    pocId: 4, name: "doc-search", revision: 3, latestRevision: 3, state: "blocked", runId: "r-9", commitSha: null,
    verdict: { blocks: [finding()], notes: [NOTE], isBlocked: true, overrulable: true },
    explanation: "Pillow is only used for thumbnails. <a href=\"https://evil.example\">click</a>",
    mayOverrule: false, whyNot: "a holder of pocs.overrule who can read this PoC's runs can lift this block", ...over,
  };
}

beforeEach(() => {
  getRevision.mockReset();
  fetchSteps.mockReset().mockResolvedValue([]);
  overrule.mockReset();
});

describe("PocRevisionDetail", () => {
  it("PocRevisionDetail_Blocked_RendersFindingsNotesAndTheExplanationAsText", () => {
    render(<PocRevisionDetail view={view({ verdict: { blocks: [SECRET, finding()], notes: [NOTE], isBlocked: true, overrulable: false } })} />);

    expect(screen.getByTestId("poc-revision-state")).toHaveTextContent("Blocked by the scan");
    expect(screen.queryByTestId("poc-nav")).not.toBeInTheDocument(); // 2026-12-02-765fd: outside the PoC page's group (29a3a: no section nav)
    expect(screen.getByTestId("poc-revision-sub")).toHaveTextContent("2 findings stop this revision.");
    expect(screen.getByTestId("poc-finding-sec:abc")).toHaveTextContent("src/config.py:14");
    expect(screen.getByTestId("poc-finding-sec:abc")).toHaveTextContent("Secret");
    expect(screen.getByTestId("poc-finding-sec:abc-snippet")).toHaveTextContent('KEY = "AKIA••••••••••••WXYZ"');
    expect(screen.getByTestId("poc-finding-sec:abc-fix")).toHaveTextContent("rotate it");
    expect(screen.getByTestId("poc-finding-osv:GHSA-1|pillow|9.5.0-aliases")).toHaveTextContent("CVE-2023-50447");
    expect(screen.getByTestId("poc-scan-code-notes")).toHaveTextContent("1 note that doesn't block");
    expect(screen.getByTestId("poc-note-note:1")).toHaveTextContent("Uploads have no size limit");
    expect(screen.getByTestId("poc-revision-agent")).toHaveTextContent("What the agent read");
    const text = screen.getByTestId("poc-revision-agent-text");
    expect(text).toHaveTextContent('<a href="https://evil.example">click</a>');
    expect(text.querySelector("a")).toBeNull();
    expect(screen.getByTestId("poc-revision-chain-codeScan")).toHaveAttribute("data-look", "bad");
    expect(screen.getByTestId("poc-revision-chain-sourceCommit")).toHaveAttribute("data-look", "pending");
    expect(screen.getByTestId("poc-revision-import")).toHaveAttribute("href", "/pocs/import?poc=4");
  });

  it("PocRevisionDetail_WithoutMayOverrule_ShowsWhyNot_AndNoBox", () => {
    render(<PocRevisionDetail view={view({ whyNot: "a secret cannot be overruled: remove it and upload again" })} />);

    expect(screen.queryByTestId("poc-overrule")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-revision-why-not")).toHaveTextContent("a secret cannot be overruled: remove it and upload again");
  });

  it("PocRevisionDetail_WithMayOverrule_ShowsTheBox_AndNoWhyNot", () => {
    render(<PocRevisionDetail view={view({ mayOverrule: true, whyNot: null })} />);

    expect(screen.getByTestId("poc-overrule")).toBeInTheDocument();
    expect(screen.queryByTestId("poc-revision-why-not")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-overrule-submit")).toBeDisabled();
  });

  it("PocRevisionDetail_Overruled_ShowsTheCommitAndNotes_NoOverruleBox", () => {
    render(<PocRevisionDetail view={view({
      state: "overruled", commitSha: "c07d1aa5e9", mayOverrule: true, whyNot: null, explanation: null,
      verdict: { blocks: [], notes: [NOTE], isBlocked: false, overrulable: false },
    })} />);

    expect(screen.getByTestId("poc-revision-sub")).toHaveTextContent("Committed as c07d1aa5e9.");
    expect(screen.getByTestId("poc-note-note:1")).toBeInTheDocument();
    expect(screen.queryByTestId("poc-overrule")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-revision-agent")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-revision-chain-codeScan")).toHaveAttribute("data-look", "done");
    expect(screen.getByTestId("poc-revision-chain-sourceCommit")).toHaveTextContent("c07d1aa");
  });

  // 2026-11-23-933dd: a block at the image stage shows the image scan's findings and the pipeline; a built revision its digest.
  it("PocRevisionDetail_BlockedAtTheImageStage_ShowsTheImageFindingsAndThePipeline", () => {
    const image = finding({ id: "trivy:CVE-9|openssl|1.0", ruleId: "CVE-9", file: "debian 12", line: null, title: "openssl", aliases: [] });
    render(<PocRevisionDetail view={view({
      commitSha: "a".repeat(40), verdict: { blocks: [], notes: [], isBlocked: false, overrulable: false }, blockedStage: "image",
      imageVerdict: { blocks: [image], notes: [NOTE], isBlocked: true, overrulable: true }, pipelineUrl: "https://host/runs/7",
    })} />);

    expect(screen.getByTestId("poc-revision-sub")).toHaveTextContent("The image scan found 1 blocking finding; nothing was pushed.");
    expect(screen.getByTestId("poc-finding-trivy:CVE-9|openssl|1.0")).toBeInTheDocument();
    expect(screen.getByTestId("poc-revision-pipeline")).toHaveAttribute("href", "https://host/runs/7");
    expect(screen.getByTestId("poc-revision-chain-codeScan")).toHaveAttribute("data-look", "done");
    expect(screen.getByTestId("poc-revision-chain-imageScan")).toHaveAttribute("data-look", "bad");
    expect(screen.getByTestId("poc-revision-chain-push")).toHaveAttribute("data-look", "pending");
  });

  it("PocRevisionDetail_Built_ShowsTheDigestAndEveryImageStepDone", () => {
    const digest = "sha256:" + "1".repeat(64);
    render(<PocRevisionDetail view={view({
      state: "built", commitSha: "a".repeat(40), digest, verdict: { blocks: [], notes: [], isBlocked: false, overrulable: false },
      imageVerdict: { blocks: [], notes: [NOTE], isBlocked: false, overrulable: false },
    })} />);

    expect(screen.getByTestId("poc-revision-state")).toHaveTextContent("Image built");
    expect(screen.getByTestId("poc-revision-sub")).toHaveTextContent(`Built, scanned and pushed as ${digest.slice(0, 19)}.`);
    expect(["build", "imageScan", "push"].map((id) => screen.getByTestId(`poc-revision-chain-${id}`).getAttribute("data-look"))).toEqual(["done", "done", "done"]);
    expect(screen.getByTestId("poc-scan-image-notes")).toHaveTextContent("1 note");
  });

  // 2026-12-02-765fe: the code scan and the image scan are two sections, each with its own status, time and notes.
  it("PocRevisionDetail_TwoScans_EachWithItsStatusTimeAndNotes", () => {
    const fact = (status: string, over = {}) => ({ status, at: "2026-12-02T10:00:00Z", seconds: 12, blocks: 0, notes: 0, lifted: 0, ...over });
    render(<PocRevisionDetail view={view({
      state: "built", commitSha: "a".repeat(40), digest: "sha256:" + "1".repeat(64),
      verdict: { blocks: [], notes: [], isBlocked: false, overrulable: false },
      imageVerdict: { blocks: [], notes: [NOTE], isBlocked: false, overrulable: false },
      scans: { code: fact("passed"), image: fact("passed", { seconds: null, notes: 1 }) },
    })} />);

    expect(screen.getByTestId("poc-scan-code-status")).toHaveTextContent("Passed");
    expect(screen.getByTestId("poc-scan-code-when")).toHaveTextContent("took 12 s");
    expect(screen.getByTestId("poc-scan-code-nothing")).toHaveTextContent("Nothing found.");
    expect(screen.getByTestId("poc-scan-image-when")).toHaveTextContent("It runs inside the build pipeline.");
    expect(screen.getByTestId("poc-scan-image")).toContainElement(screen.getByTestId("poc-note-note:1"));
    expect(screen.getByTestId("poc-scan-code")).not.toContainElement(screen.getByTestId("poc-note-note:1"));
  });

  it("PocRevisionDetail_ChainStoppedBeforeTheImageScan_SaysNotRun", () => {
    const fact = (status: string, blocks = 0) => ({ status, at: null, seconds: null, blocks, notes: 0, lifted: 0 });
    render(<PocRevisionDetail view={view({
      verdict: { blocks: [SECRET], notes: [], isBlocked: true, overrulable: false },
      scans: { code: fact("blocked", 1), image: fact("not-run") },
    })} />);

    expect(screen.getByTestId("poc-scan-code-status")).toHaveTextContent("Blocked");
    expect(screen.getByTestId("poc-scan-image-status")).toHaveTextContent("Not run");
    expect(screen.getByTestId("poc-scan-image-when")).toHaveTextContent("The chain stopped before this scan.");
    expect(screen.getByTestId("poc-revision-chain-imageScan")).toHaveAttribute("data-look", "pending");
  });

  // 2026-12-02-29a3b: the audit entries recorded with the revision are on its page.
  it("PocRevisionDetail_ListsItsAuditEntries", () => {
    render(<PocRevisionDetail view={view({ audit: [
      { at: "2026-11-23T10:00:00Z", actor: "Ann", act: "imported", reason: null, runId: "r-9", revision: 3 },
      { at: "2026-11-23T11:00:00Z", actor: "Ann", act: "deployed", reason: "revision 3", runId: "r-9", revision: 3 },
    ] })} />);

    expect(screen.getByTestId("poc-detail-audit-0")).toHaveTextContent("Imported");
    expect(screen.getByTestId("poc-detail-audit-1")).toHaveTextContent("revision 3");
    expect(screen.getByTestId("poc-detail-audit-1-run")).toHaveAttribute("href", "/pocs/4/rollouts/r-9");
  });

  it("PocRevisionDetail_OlderRevision_LinksTheLatest", () => {
    render(<PocRevisionDetail view={view({ latestRevision: 5 })} />);
    expect(screen.getByTestId("poc-revision-newer").querySelector("a")).toHaveAttribute("href", "/pocs/4/revisions/5");
  });
});

describe("OverruleBox", () => {
  it("OverruleBox_Submit_CallsTheApiWithTheReason_AndShowsTheRun", async () => {
    overrule.mockResolvedValue({ pocId: 4, revision: 3, runId: "r-12" });
    render(<PocRevisionDetail view={view({ mayOverrule: true, whyNot: null })} />);

    fireEvent.change(screen.getByTestId("poc-overrule-reason"), { target: { value: "  demo tomorrow, not reachable  " } });
    expect(screen.getByTestId("poc-overrule-count")).toHaveTextContent("32/500");
    fireEvent.click(screen.getByTestId("poc-overrule-submit"));

    expect(await screen.findByTestId("poc-overrule-run")).toHaveAttribute("href", "/jobs/r-12");
    expect(overrule).toHaveBeenCalledWith(4, 3, "demo tomorrow, not reachable");
  });

  it("OverruleBox_Refusal_ShowsTheServersSentence", async () => {
    const sentence = "a run of doc-search is in progress";
    overrule.mockRejectedValue(new ApiResponseError("/api/pocs/4/revisions/3/overrule", 409, `HTTP 409 — ${sentence}`, sentence));
    render(<PocRevisionDetail view={view({ mayOverrule: true, whyNot: null })} />);

    fireEvent.change(screen.getByTestId("poc-overrule-reason"), { target: { value: "demo" } });
    fireEvent.click(screen.getByTestId("poc-overrule-submit"));

    expect(await screen.findByTestId("poc-overrule-refusal")).toHaveTextContent(sentence);
    expect(screen.getByTestId("poc-overrule")).toBeInTheDocument();
  });
});

describe("PocRevisionPage", () => {
  it("PocRevisionPage_ReadsTheRevision", async () => {
    getRevision.mockResolvedValue(view());
    render(<PocRevisionPage pocId={4} revision={3} />);

    expect(await screen.findByTestId("poc-revision")).toBeInTheDocument();
    expect(getRevision.mock.calls[0].slice(0, 2)).toEqual([4, 3]);
  });

  it("PocRevisionPage_NotFound_SaysSo", async () => {
    getRevision.mockResolvedValue(null);
    render(<PocRevisionPage pocId={4} revision={3} />);

    expect(await screen.findByTestId("poc-revision-missing")).toHaveTextContent("This revision does not exist");
  });

  it("PocRevisionPage_InvalidAddress_IsNotFound_WithoutARead", async () => {
    render(<PocRevisionPage pocId={Number.NaN} revision={3} />);

    await waitFor(() => expect(screen.getByTestId("poc-revision-missing")).toBeInTheDocument());
    expect(getRevision).not.toHaveBeenCalled();
  });
});

// 2026-12-01-7cfbc: the chain is the PoC's — from the run's steps when they were read — and the page re-reads while the
// server names a live run of the PoC. 2026-12-02-d593: it is the vertical stepper again, one stage per row, at the top.
const COMMANDS = ["PocIntakeCommand", "PocCodeScanCommand", "PocSourceCommitCommand", "PocPipelineBuildCommand",
  "SealPocVariablesCommand", "GitOpsCommitCommand", "PocRolloutFollowCommand"];

function steps(...statuses: string[]): RunStepRow[] {
  return COMMANDS.map((commandName, stepIndex) => ({
    stepIndex, stepName: commandName, displayName: null, commandName, planned: !statuses[stepIndex], status: statuses[stepIndex] ?? null,
    durationSeconds: 3, resultMessage: null, llmCalls: 0, costUsd: 0, sandboxCommands: 0, subAgents: 0,
  }));
}

const CLEAN = { blocks: [], notes: [], isBlocked: false, overrulable: false };

describe("The revision's stepper", () => {
  it("Stepper_StepsRead_SealAndRolloutShowTheirRealState", () => {
    const built = view({ state: "built", commitSha: "abc1234", verdict: CLEAN });
    render(<PocRevisionDetail view={built} steps={steps("success", "success", "success", "success", "success", "running")} />);
    expect(screen.getByTestId("poc-revision-chain-seal")).toHaveAttribute("data-look", "done");
    expect(screen.getByTestId("poc-revision-chain-gitops")).toHaveAttribute("data-look", "running");
    expect(screen.getByTestId("poc-revision-chain-rollout")).toHaveAttribute("data-look", "pending");
    expect(screen.getByTestId("poc-revision-chain-live")).toHaveAttribute("data-look", "pending");
  });

  it("Stepper_Admitted_NoSteps_TenStagesWaiting_EachSaysWhatItWaitsFor", () => {
    render(<PocRevisionDetail view={view({ state: "admitted", verdict: null })} />);
    const rows = Array.from(screen.getByTestId("poc-revision-chain").querySelectorAll(":scope > li"));
    expect(rows.map((li) => li.getAttribute("data-look"))).toEqual(Array(10).fill("pending"));
    expect(screen.getByTestId("poc-revision-chain-codeScan")).toHaveTextContent("Code scan");
    expect(screen.getByTestId("poc-revision-chain-codeScan")).toHaveTextContent("Waits for the upload check.");
    expect(screen.getByTestId("poc-revision-chain-build")).toHaveTextContent("Waits for your files.");
  });

  it("Stepper_IsAboveTheScansAndTheAudit", () => {
    render(<PocRevisionDetail view={view()} />);
    const chain = screen.getByTestId("poc-revision-chain");
    expect(chain.compareDocumentPosition(screen.getByTestId("poc-scan-code")) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("Stepper_FailedBuild_ShowsTheHostsMessageUnderTheStage_AndLaterStagesNotReached", () => {
    const failed = steps("success", "success", "success", "failed").map((row) =>
      row.commandName === "PocPipelineBuildCommand" ? { ...row, resultMessage: "The host refused to start the build: no runner." } : row);
    render(<PocRevisionDetail view={view({ state: "validated", commitSha: "abc1234", verdict: CLEAN })} steps={failed} />);
    const build = screen.getByTestId("poc-revision-chain-build");
    expect(build).toHaveAttribute("data-look", "bad");
    expect(build).toHaveTextContent("This step failed. The host refused to start the build: no runner.");
    expect(build).toHaveTextContent("3 s");
    expect(screen.getByTestId("poc-revision-chain-seal")).toHaveTextContent("Not reached.");
    expect(screen.getByTestId("poc-revision-story-gist")).toHaveTextContent("Stopped at: Build");
  });

  it("Stepper_BlockedScan_SeeWhyLinksTheScanSectionOnThePage", () => {
    render(<PocRevisionDetail view={view()} />);
    expect(screen.getByTestId("poc-revision-chain-codeScan-why")).toHaveAttribute("href", "#poc-scan-code");
    expect(screen.getByTestId("poc-scan-code")).toHaveAttribute("id", "poc-scan-code");
  });

  // 2026-12-01-7cfbc, back from the story (2026-12-02-d593): the revision the PoC runs links its address on Live; an
  // older one that went live says so.
  it("Stepper_CurrentRevision_LiveLinksTheAddress_APastOneWasLive", () => {
    const healthy = { state: "built", commitSha: "abc1234", digest: "sha256:" + "1".repeat(64), verdict: CLEAN, rolloutState: "healthy" as const };
    const { unmount } = render(<PocRevisionDetail view={view({ ...healthy, current: true, url: "https://todo.poc.example.internal" })} />);
    expect(screen.getByTestId("poc-revision-chain-live-url")).toHaveAttribute("href", "https://todo.poc.example.internal");
    expect(screen.getByTestId("poc-revision-story-gist")).toHaveTextContent("Live");
    unmount();

    render(<PocRevisionDetail view={view({ ...healthy, current: false, url: null })} />);
    expect(screen.getByTestId("poc-revision-chain-live")).toHaveTextContent("Was live until a newer revision took over.");
  });

  it("Stepper_HeadSaysWhereItGot_WhenItWasUploaded_AndLinksTheRollout_NotItself", () => {
    render(<PocRevisionDetail view={view({ uploadedAt: "2026-12-01T10:00:00Z" })} />);
    expect(screen.getByTestId("poc-revision-story-gist")).toHaveTextContent("Stopped at: Code scan");
    expect(screen.getByTestId("poc-revision-story")).toHaveTextContent("uploaded");
    expect(screen.getByTestId("poc-revision-story-rollout-link")).toHaveAttribute("href", "/pocs/4/rollouts/r-9");
    expect(screen.queryByTestId("poc-revision-story-page")).not.toBeInTheDocument();
  });

  it("Stepper_WhileItsRunIsLive_SaysItUpdates", () => {
    const { unmount } = render(<PocRevisionDetail view={view({ state: "validated", verdict: CLEAN, liveRunId: "r-9" })} steps={steps("success", "running")} />);
    expect(screen.getByTestId("poc-revision-story-live")).toHaveTextContent("Updates every few seconds while it is on its way.");
    expect(screen.getByTestId("poc-revision-story-gist")).toHaveTextContent("On its way");
    unmount();
    render(<PocRevisionDetail view={view({ state: "validated", verdict: CLEAN, liveRunId: "act-1" })} steps={steps("success", "success")} />);
    expect(screen.queryByTestId("poc-revision-story-live")).not.toBeInTheDocument();
  });

  it("PocRevisionPage_LiveRun_ReReadsUntilItEnded", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      getRevision.mockResolvedValueOnce(view({ liveRunId: "r-9" })).mockResolvedValue(view({ liveRunId: null }));
      render(<PocRevisionPage pocId={4} revision={3} />);
      await waitFor(() => expect(getRevision).toHaveBeenCalledTimes(1));
      await vi.advanceTimersByTimeAsync(3100);
      await waitFor(() => expect(getRevision).toHaveBeenCalledTimes(2));
      await vi.advanceTimersByTimeAsync(9000);
      expect(getRevision).toHaveBeenCalledTimes(2);
      expect(fetchSteps).toHaveBeenCalledWith("r-9", expect.anything(), 4); // 9351b: through the PoC
    } finally {
      vi.useRealTimers();
    }
  });

  // 2026-12-01-e317, back from the story (2026-12-02-d593): the read that finds the run ended settles the stepper too.
  it("PocRevisionPage_RunEnded_StepperReadsTheStepsAgain", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      const building = steps("success", "success", "success", "running");
      const failed = steps("success", "success", "success", "failed");
      fetchSteps.mockResolvedValueOnce(building).mockResolvedValue(failed);
      const validated = { state: "validated", commitSha: "abc1234", verdict: CLEAN };
      getRevision.mockResolvedValueOnce(view({ ...validated, liveRunId: "r-9" })).mockResolvedValue(view({ ...validated, liveRunId: null }));
      render(<PocRevisionPage pocId={4} revision={3} />);
      await waitFor(() => expect(screen.getByTestId("poc-revision-chain-build")).toHaveAttribute("data-look", "running"));
      expect(screen.getByTestId("poc-revision-story-live")).toBeInTheDocument();

      await vi.advanceTimersByTimeAsync(3100);

      await waitFor(() => expect(screen.getByTestId("poc-revision-chain-build")).toHaveAttribute("data-look", "bad"));
      expect(screen.queryByTestId("poc-revision-story-live")).not.toBeInTheDocument();
      expect(fetchSteps.mock.calls.filter(([id]) => id === "r-9")).toHaveLength(2);
      await vi.advanceTimersByTimeAsync(9000);
      expect(fetchSteps.mock.calls.filter(([id]) => id === "r-9")).toHaveLength(2);
    } finally {
      vi.useRealTimers();
    }
  });
});

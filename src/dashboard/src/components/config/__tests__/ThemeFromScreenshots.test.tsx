import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { EventType, type RunEvent } from "@/types/hub-events";

// 2026-12-03-2ab4d: the Appearance page's From screenshots tab — the upload starts a run and the page follows its
// events: a ThemeDraftRead renders the tokens with swatches and the problems left, 'Apply to the form' makes the
// form's DESIGN.md the draft without a request, and a run that ends without one shows why.

vi.mock("@/lib/auth/session", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/auth/session")>()),
  currentAccessToken: async () => null,
}));

let runEvents: RunEvent[] = [];
const runIdsAsked: (string | null)[] = [];
vi.mock("@/hooks/useRunEvents", () => ({
  useRunEvents: (runId: string | null) => {
    runIdsAsked.push(runId);
    return runId ? runEvents : [];
  },
}));

import { AppearancePage } from "../AppearancePage";

const RUN_ID = "run-theme-7";
const STORED = { designMd: "", productName: "Harbour Desk", subtitle: null, sidebar: "neutral", logo: null, logoMaxKb: 64 };
const DRAFT = [
  "---",
  "name: harbour",
  "colors:",
  '  app-ground-light: "#ffffff"',
  '  app-brand-light: "#0011cc"',
  '  app-on-brand-light: "#ffffff"',
  "typography:",
  "  body-sm:",
  '    fontFamily: "Inter, sans-serif"',
  "---",
  "",
  "A light console with a blue header bar.",
  "",
].join("\n");

interface Call { method: string; url: string }
let calls: Call[];

function json(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });
}

const base = { runId: RUN_ID, timestamp: "2026-12-03T10:00:00Z" };
const drafted = (problems: string[]): RunEvent => ({ ...base, type: EventType.ThemeDraftRead, designMd: DRAFT, problems });

beforeEach(() => {
  calls = [];
  runEvents = [];
  runIdsAsked.length = 0;
  vi.stubGlobal("fetch", vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = String(input);
    const method = init?.method ?? "GET";
    calls.push({ method, url });
    if (url.endsWith("/api/config/theme/read")) return json(202, { runId: RUN_ID });
    if (url.endsWith("/api/config/settings/theme/check")) return json(200, { problems: [] });
    if (url.endsWith("/api/config/settings/theme")) return json(200, STORED);
    return json(404, {});
  }));
});

afterEach(() => {
  vi.unstubAllGlobals();
  window.sessionStorage.clear();
});

async function upload() {
  const view = render(<AppearancePage />);
  await screen.findByTestId("appearance-product-name");
  fireEvent.click(screen.getByTestId("appearance-tab-shots"));
  const shot = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], "console.png", { type: "image/png" });
  await act(async () => fireEvent.change(screen.getByTestId("appearance-shots-input"), { target: { files: [shot] } }));
  await waitFor(() => expect(runIdsAsked).toContain(RUN_ID));
  return view;
}

describe("ThemeFromScreenshots", () => {
  it("Upload_PostsTheScreenshots_AndFollowsTheRunWithItsLink", async () => {
    await upload();
    expect(calls.some((c) => c.method === "POST" && c.url.endsWith("/api/config/theme/read"))).toBe(true);
    expect(screen.getByTestId("appearance-shots-run")).toHaveAttribute("href", `/jobs/${RUN_ID}`);
  });

  it("ThemeDraftRead_RendersSwatches_AndApplyMakesTheFormsDesignMdTheDraft_WithoutARequest", async () => {
    runEvents = [drafted([])];
    const view = await upload();
    view.rerender(<AppearancePage />);
    const swatches = await screen.findAllByTestId("appearance-shots-swatch");
    expect(swatches).toHaveLength(3);
    expect(swatches[0]).toHaveStyle({ background: "#0011cc" }); // brand first, as the form lists it
    expect(screen.getByTestId("appearance-shots-tokens")).toHaveTextContent("Inter, sans-serif");
    expect(screen.queryByTestId("appearance-shots-problems")).toBeNull();

    const before = calls.length;
    fireEvent.click(screen.getByTestId("appearance-shots-apply"));
    expect(calls.slice(before).filter((c) => c.method !== "GET" && !c.url.endsWith("/theme/check"))).toEqual([]);
    fireEvent.click(screen.getByTestId("appearance-raw-toggle"));
    expect((screen.getByTestId("appearance-raw") as HTMLTextAreaElement).value).toBe(DRAFT);
    expect(screen.getByTestId("appearance-save")).not.toBeDisabled();
  });

  it("ThemeDraftRead_WithProblems_ListsThem", async () => {
    runEvents = [drafted(["theme.design_md (light): app-on-brand #ffffff on app-brand #33aaff is 2.6:1"])];
    const view = await upload();
    view.rerender(<AppearancePage />);
    expect(await screen.findByTestId("appearance-shots-problem")).toHaveTextContent("app-on-brand #ffffff on app-brand #33aaff is 2.6:1");
  });

  it("ARunThatFails_ShowsItsReason", async () => {
    runEvents = [{
      ...base, type: EventType.RunFinished, status: "failed", prUrl: null, finishedAt: base.timestamp, costUsd: null,
      summary: "The admin agent (dialogue.admin_agent) cannot see images: its supports_vision is false.",
    }];
    const view = await upload();
    view.rerender(<AppearancePage />);
    expect(await screen.findByTestId("appearance-shots-state")).toHaveTextContent("supports_vision is false");
    expect(screen.queryByTestId("appearance-shots-apply")).toBeNull();
  });

  // Review of 2ab4c: the tab is kept mounted, so switching away and back keeps the run being followed.
  it("TabSwitch_AwayAndBack_KeepsTheRun", async () => {
    await upload();
    fireEvent.click(screen.getByTestId("appearance-tab-hand"));
    fireEvent.click(screen.getByTestId("appearance-tab-shots"));
    expect(screen.getByTestId("appearance-shots-run")).toHaveAttribute("href", `/jobs/${RUN_ID}`);
  });

  // Review of 2ab4c: only the latest upload's answer lands; a first POST answering late does not overwrite it.
  it("TwoUploads_TheFirstAnswersLast_TheSecondsRunStays", async () => {
    const answers: ((runId: string) => void)[] = [];
    vi.stubGlobal("fetch", vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);
      if (url.endsWith("/api/config/theme/read")) return new Promise<Response>((resolve) => answers.push((runId) => resolve(json(202, { runId }))));
      if (url.endsWith("/api/config/settings/theme/check")) return json(200, { problems: [] });
      if (url.endsWith("/api/config/settings/theme") && (init?.method ?? "GET") === "GET") return json(200, STORED);
      return json(404, {});
    }));
    render(<AppearancePage />);
    await screen.findByTestId("appearance-product-name");
    fireEvent.click(screen.getByTestId("appearance-tab-shots"));
    const shot = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], "console.png", { type: "image/png" });
    const input = screen.getByTestId("appearance-shots-input");
    await act(async () => fireEvent.change(input, { target: { files: [shot] } }));
    await act(async () => fireEvent.change(input, { target: { files: [shot, shot] } }));
    await waitFor(() => expect(answers).toHaveLength(2));
    await act(async () => answers[1]("run-second"));
    await act(async () => answers[0]("run-first"));
    expect(screen.getByTestId("appearance-shots-run")).toHaveAttribute("href", "/jobs/run-second");
  });

  // Operator feedback: following the run link must not lose the read.
  it("RunLink_OpensInANewTab", async () => {
    runEvents = [];
    await upload();
    const link = await screen.findByTestId("appearance-shots-run");
    expect(link).toHaveAttribute("target", "_blank");
  });

  it("Resume_ALeftPage_ReopensOnTheScreenshotsTab_AndFollowsTheSameRun", async () => {
    runEvents = [drafted([])];
    const first = await upload();
    first.unmount();
    runIdsAsked.length = 0;

    render(<AppearancePage />);
    await screen.findByTestId("appearance-shots-apply");
    expect(runIdsAsked).toContain(RUN_ID);
    expect(calls.filter((c) => c.url.endsWith("/api/config/theme/read"))).toHaveLength(1);
  });
});

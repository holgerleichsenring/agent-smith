import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PocDetail } from "@/lib/pocsApi";
import { pocTabOf, pocTabPath, type PocTab } from "@/lib/pocRevisionPath";
import { PocDetailPage } from "../PocDetailPage";

// 2026-12-02-765fd: the PoC page is a frame and four tabs with their own addresses. The header and the act under way sit
// above every tab; each tab shows only its own sections; a tab switch keeps the page's state (the act under way, the one
// reminder-seen post); the danger zone ends Settings; the header holds no edits.

const getDetail = vi.fn();
const getRevisions = vi.fn();
const postAct = vi.fn();
const postSeen = vi.fn();

vi.mock("@/lib/pocsApi", () => ({
  getPocDetail: (...args: unknown[]) => getDetail(...args),
  getPocRevisions: (...args: unknown[]) => getRevisions(...args),
  postPocAct: (...args: unknown[]) => postAct(...args),
  getPocVariables: () => Promise.resolve({ variables: [] }),
  putPocVariables: vi.fn(),
  postPocReminderSeen: (...args: unknown[]) => postSeen(...args),
  postPocExtend: vi.fn(),
  getPocImage: () => Promise.resolve(null),
  putPocImage: vi.fn(),
  putPocTitle: vi.fn(),
  putPocAddress: vi.fn(),
  checkPocAddress: vi.fn(),
  deletePocImage: vi.fn(),
  retryPocRevision: vi.fn(),
}));
vi.mock("@/lib/runStepsApi", () => ({ fetchRunSteps: () => Promise.resolve([]) }));
const pathname = { current: "/pocs/4" };
vi.mock("next/navigation", async (original) => ({
  ...(await original<typeof import("next/navigation")>()),
  usePathname: () => pathname.current,
}));

function detail(over: Partial<PocDetail> = {}): PocDetail {
  return {
    id: 4, name: "4-todo", title: "To-do", address: "todo", project: "poc-ann", target: "main", host: "todo.poc.example.internal",
    url: "https://todo.poc.example.internal", state: "ready", ownerName: "Ann", lastRunId: "r-9",
    desired: { replicas: 1, revision: 3, imageDigest: "sha256:" + "a".repeat(64), readinessPath: null },
    deletePending: false, mayAct: true, acts: { stop: true, start: false, rollback: true, apply: true, delete: true, remove: true },
    readinessPathMaxChars: 200, audit: [],
    lifetime: { expiresAt: "2026-12-07T12:00:00Z", daysLeft: 13, windowOpen: true, expired: false, extensions: 0, ownerAllowance: 2, mayExtend: true },
    ...over,
  };
}

const SECTIONS: Record<PocTab, string> = {
  running: "poc-tab-panel-running", history: "poc-tab-panel-history", settings: "poc-tab-panel-settings", people: "poc-tab-panel-people",
};

beforeEach(() => {
  for (const mock of [getDetail, getRevisions, postAct, postSeen]) mock.mockReset();
  getDetail.mockImplementation(() => Promise.resolve(detail()));
  getRevisions.mockResolvedValue({ revisions: [] });
  postSeen.mockResolvedValue(undefined);
});

describe("PocTabs", () => {
  it.each(["running", "history", "settings", "people"] as PocTab[])("Tab_%s_IsCurrent_AndShowsOnlyItsSections", async (tab) => {
    render(<PocDetailPage pocId={4} tab={tab} />);
    await screen.findByTestId("poc-detail");

    expect(screen.getByTestId(`poc-tab-${tab}`)).toHaveAttribute("aria-current", "page");
    expect(screen.getByTestId(`poc-tab-${tab}`)).toHaveAttribute("href", pocTabPath(4, tab));
    for (const [other, id] of Object.entries(SECTIONS)) {
      if (other === tab) expect(screen.getByTestId(id)).toBeInTheDocument();
      else expect(screen.queryByTestId(id)).not.toBeInTheDocument();
    }
    expect(screen.getByTestId("poc-detail-header")).toBeInTheDocument();
  });

  it("ASwitch_KeepsThePendingActUnderTheHeader_AndPostsSeenOnce", async () => {
    postAct.mockReturnValue(new Promise(() => undefined));
    const view = render(<PocDetailPage pocId={4} tab="running" />);
    await screen.findByTestId("poc-detail");
    fireEvent.click(screen.getByTestId("poc-detail-act-apply"));
    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "pending");

    view.rerender(<PocDetailPage pocId={4} tab="settings" />);

    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "pending");
    expect(screen.getByTestId("poc-detail-readiness-save")).toBeDisabled();
    await waitFor(() => expect(postSeen).toHaveBeenCalledTimes(1));
  });

  it("Settings_ListsItsSectionsInOrder_TheDangerZoneLast", async () => {
    render(<PocDetailPage pocId={4} tab="settings" />);
    await screen.findByTestId("poc-detail");

    const links = Array.from(screen.getByTestId("poc-settings-nav").querySelectorAll("a")).map((a) => a.getAttribute("href"));
    expect(links).toEqual(["#poc-settings-variables", "#poc-settings-readiness", "#poc-settings-naming", "#poc-settings-image",
      "#poc-settings-lifetime", "#poc-settings-danger"]);
    expect(screen.getByTestId("poc-settings-danger")).toContainElement(screen.getByTestId("poc-detail-danger-remove"));
  });

  it("Header_HoldsNoEdits_OpensTheLiveAddress_AndOffersTheNextVersion", async () => {
    render(<PocDetailPage pocId={4} tab="running" />);
    const header = await screen.findByTestId("poc-detail-header");

    expect(header.querySelector(".poc-edit")).toBeNull();
    expect(screen.getByTestId("poc-detail-url")).toHaveAttribute("href", "https://todo.poc.example.internal");
    expect(screen.getByTestId("poc-detail-new-version")).toHaveTextContent("Import new version");
    expect(screen.getByTestId("poc-detail-state-revision")).toHaveTextContent("Revision r3");
    expect(screen.getByTestId("poc-detail-days-left")).toHaveTextContent("13 days left");
  });

  it("Header_WithoutALiveAddress_HasNoOpen_AndForWhoMayNotAct_NoNextVersion", async () => {
    getDetail.mockImplementation(() => Promise.resolve(detail({ url: null, mayAct: false })));
    render(<PocDetailPage pocId={4} tab="running" />);
    await screen.findByTestId("poc-detail-header");

    expect(screen.queryByTestId("poc-detail-url")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-detail-new-version")).not.toBeInTheDocument();
  });

  it("WithoutATab_ThePageReadsItFromTheAddress", async () => {
    pathname.current = "/pocs/4/settings";
    try {
      render(<PocDetailPage pocId={4} />);
      await screen.findByTestId("poc-detail");
      expect(screen.getByTestId("poc-tab-settings")).toHaveAttribute("aria-current", "page");
      expect(screen.getByTestId("poc-tab-panel-settings")).toBeInTheDocument();
    } finally {
      pathname.current = "/pocs/4";
    }
  });

  // 2026-12-02-765fe: History marks each revision's two scans; Running says what the live revision's scans found.
  it("Scans_MarkedOnHistoryRows_AndOneLineOnRunning", async () => {
    const fact = (status: string, notes = 0) => ({ status, at: null, seconds: null, blocks: 0, notes, lifted: 0 });
    getRevisions.mockResolvedValue({ revisions: [{
      number: 3, state: "built", digest: "sha256:" + "a".repeat(64), rolloutState: "healthy", rolloutAt: null, runId: "r-3",
      commitSha: "abc1234def", mayRollBack: false, current: true, uploadedAt: "2026-12-01T10:00:00Z", blockedStage: null,
      scans: { code: fact("passed"), image: fact("passed", 2) },
    }] });
    const view = render(<PocDetailPage pocId={4} tab="running" />);
    await screen.findByTestId("poc-detail");

    await waitFor(() => expect(screen.getByTestId("poc-running-last-scan")).toHaveTextContent("Last scan: nothing blocks · 2 notes"));
    expect(screen.getByTestId("poc-running-last-scan-link")).toHaveAttribute("href", "/pocs/4/revisions/3");
    expect(screen.getByTestId("poc-running-source")).toHaveTextContent("abc1234");

    view.rerender(<PocDetailPage pocId={4} tab="history" />);
    expect(screen.getByTestId("poc-detail-revision-3-scans")).toHaveTextContent("Code ✓ · Image ✓ 2 notes");
  });

  it("Scans_ALiveRevisionWithoutAnImageReport_SaysSoOnRunning", async () => {
    const fact = (status: string) => ({ status, at: null, seconds: null, blocks: 0, notes: 0, lifted: 0 });
    getRevisions.mockResolvedValue({ revisions: [{
      number: 3, state: "built", digest: "sha256:" + "a".repeat(64), rolloutState: "healthy", rolloutAt: null, runId: "r-3",
      commitSha: "abc1234def", mayRollBack: false, current: true, uploadedAt: null, blockedStage: null,
      scans: { code: fact("passed"), image: fact("no-report") },
    }] });
    render(<PocDetailPage pocId={4} tab="running" />);

    await waitFor(() => expect(screen.getByTestId("poc-running-last-scan")).toHaveTextContent("Code ✓ · Image no scan report"));
    expect(screen.getByTestId("poc-running-last-scan")).not.toHaveTextContent("nothing blocks");
  });

  it("pocTabOf_ReadsTheTabFromTheAddress", () => {
    expect(pocTabOf("/pocs/4")).toBe("running");
    expect(pocTabOf("/pocs/4/history")).toBe("history");
    expect(pocTabOf("/pocs/4/settings/")).toBe("settings");
    expect(pocTabOf("/pocs/4/people")).toBe("people");
    expect(pocTabOf(null)).toBe("running");
  });
});

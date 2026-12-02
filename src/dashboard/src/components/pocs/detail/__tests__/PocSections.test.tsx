import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PocDetail } from "@/lib/pocsApi";
import { POC_SECTIONS, pocSectionOf, pocSectionPath, type PocSection } from "@/lib/pocRevisionPath";
import { PocDetailPage } from "../PocDetailPage";

// 2026-12-02-765fd: the PoC page is a frame with parts of their own addresses. The header and the act under way sit above
// every part; each shows only its own content; a switch keeps the page's state (the act under way, the one reminder-seen
// post); the header holds no edits. 2026-12-02-29a3a: the parts are sections in the shared section nav — Overview,
// Deployments, then Settings: General, Variables, Readiness, People, Danger zone.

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

const SECTIONS: Record<PocSection, string> = {
  overview: "poc-section-overview", deployments: "poc-section-deployments", general: "poc-section-general",
  variables: "poc-section-variables", readiness: "poc-section-readiness", people: "poc-section-people", danger: "poc-section-danger",
};

const LABELS: Record<PocSection, string> = {
  overview: "Overview", deployments: "Deployments", general: "General", variables: "Variables", readiness: "Readiness",
  people: "People", danger: "Danger zone",
};

beforeEach(() => {
  for (const mock of [getDetail, getRevisions, postAct, postSeen]) mock.mockReset();
  getDetail.mockImplementation(() => Promise.resolve(detail()));
  getRevisions.mockResolvedValue({ revisions: [] });
  postSeen.mockResolvedValue(undefined);
});

describe("PocSections", () => {
  it.each([...POC_SECTIONS])("Section_%s_IsCurrent_AndShowsOnlyItself", async (section) => {
    render(<PocDetailPage pocId={4} section={section} />);
    await screen.findByTestId("poc-detail");

    const item = screen.getByTestId(`section-nav-item-${LABELS[section]}`);
    expect(item).toHaveAttribute("aria-current", "page");
    expect(item).toHaveAttribute("href", pocSectionPath(4, section));
    for (const [other, id] of Object.entries(SECTIONS)) {
      if (other === section) expect(screen.getByTestId(id)).toBeInTheDocument();
      else expect(screen.queryByTestId(id)).not.toBeInTheDocument();
    }
    expect(screen.getByTestId("poc-detail-header")).toBeInTheDocument();
  });

  it("Nav_ListsTheSectionsInOrder_UnderThePocsTitle_WithTheWayBackToAllPocs", async () => {
    render(<PocDetailPage pocId={4} section="overview" />);
    await screen.findByTestId("poc-detail");

    const nav = screen.getByTestId("poc-nav");
    const links = Array.from(nav.querySelectorAll("a")).map((a) => a.textContent);
    expect(links).toEqual(["All PoCs", "Overview", "Deployments", "General", "Variables", "Readiness", "People", "Danger zone"]);
    expect(screen.getByTestId("poc-nav-back")).toHaveAttribute("href", "/pocs");
    expect(screen.getByTestId("section-nav-group-To-do")).toBeInTheDocument();
    expect(screen.getByTestId("section-nav-group-Settings")).toBeInTheDocument();
    expect(screen.getByTestId("section-nav-item-Danger zone")).toHaveClass("danger");
    expect(nav).toHaveClass("strip");
  });

  it("Nav_ForWhoMayNotDelete_HasNoDangerZone_AndItsAddressSaysSo", async () => {
    getDetail.mockImplementation(() => Promise.resolve(detail({ mayAct: false })));
    render(<PocDetailPage pocId={4} section="danger" />);
    await screen.findByTestId("poc-detail");

    expect(screen.queryByTestId("section-nav-item-Danger zone")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-section-danger-none")).toHaveTextContent("There is nothing you can delete here.");
  });

  it("General_PictureBesideNameAndAddress_LifetimeAsARowBelow", async () => {
    render(<PocDetailPage pocId={4} section="general" />);
    await screen.findByTestId("poc-detail");

    const card = screen.getByTestId("poc-general-box");
    expect(card).toContainElement(screen.getByTestId("poc-settings-image-box"));
    expect(card).toContainElement(screen.getByTestId("poc-settings-naming-box"));
    expect(card.firstElementChild).toBe(screen.getByTestId("poc-settings-image-box"));
    const lifetime = screen.getByTestId("poc-detail-lifetime");
    expect(card.compareDocumentPosition(lifetime) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(lifetime).toHaveClass("poc-lifetime-row");
  });

  it("Variables_SaveAndApply_SitsInTheVariablesCardBesideAddVariable", async () => {
    render(<PocDetailPage pocId={4} section="variables" />);
    const save = await screen.findByTestId("poc-detail-variables-save");

    const card = screen.getByTestId("poc-detail-variables-table");
    expect(card).toContainElement(save);
    expect(save).toHaveTextContent("Save and apply");
    expect(save).toHaveClass("primary");
    expect(save.parentElement).toContainElement(screen.getByTestId("poc-detail-variables-table-add"));
  });

  it("ASwitch_KeepsThePendingActUnderTheHeader_AndPostsSeenOnce", async () => {
    postAct.mockReturnValue(new Promise(() => undefined));
    const view = render(<PocDetailPage pocId={4} section="overview" />);
    await screen.findByTestId("poc-detail");
    fireEvent.click(screen.getByTestId("poc-detail-act-apply"));
    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "pending");

    view.rerender(<PocDetailPage pocId={4} section="readiness" />);

    expect(screen.getByTestId("poc-act-live")).toHaveAttribute("data-outcome", "pending");
    expect(screen.getByTestId("poc-detail-readiness-save")).toBeDisabled();
    await waitFor(() => expect(postSeen).toHaveBeenCalledTimes(1));
  });

  it("Header_HoldsNoEdits_OpensTheLiveAddress_AndOffersTheNextVersion", async () => {
    render(<PocDetailPage pocId={4} section="overview" />);
    const header = await screen.findByTestId("poc-detail-header");

    expect(header.querySelector(".poc-edit")).toBeNull();
    expect(screen.getByTestId("poc-detail-url")).toHaveAttribute("href", "https://todo.poc.example.internal");
    expect(screen.getByTestId("poc-detail-new-version")).toHaveTextContent("Import new version");
    expect(screen.getByTestId("poc-detail-state-revision")).toHaveTextContent("Revision r3");
    expect(screen.getByTestId("poc-detail-days-left")).toHaveTextContent("13 days left");
  });

  it("Header_WithoutALiveAddress_HasNoOpen_AndForWhoMayNotAct_NoNextVersion", async () => {
    getDetail.mockImplementation(() => Promise.resolve(detail({ url: null, mayAct: false })));
    render(<PocDetailPage pocId={4} section="overview" />);
    await screen.findByTestId("poc-detail-header");

    expect(screen.queryByTestId("poc-detail-url")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-detail-new-version")).not.toBeInTheDocument();
  });

  it("WithoutASection_ThePageReadsItFromTheAddress", async () => {
    pathname.current = "/pocs/4/variables";
    try {
      render(<PocDetailPage pocId={4} />);
      await screen.findByTestId("poc-detail");
      expect(screen.getByTestId("section-nav-item-Variables")).toHaveAttribute("aria-current", "page");
      expect(screen.getByTestId("poc-section-variables")).toBeInTheDocument();
    } finally {
      pathname.current = "/pocs/4";
    }
  });

  // 2026-12-02-765fe: each revision's row marks its two scans (29a3b: Deployments); Overview says what the live revision's scans found.
  it("Scans_MarkedOnDeploymentRows_AndOneLineOnOverview", async () => {
    const fact = (status: string, notes = 0) => ({ status, at: null, seconds: null, blocks: 0, notes, lifted: 0 });
    getRevisions.mockResolvedValue({ revisions: [{
      number: 3, state: "built", digest: "sha256:" + "a".repeat(64), rolloutState: "healthy", rolloutAt: null, runId: "r-3",
      commitSha: "abc1234def", mayRollBack: false, current: true, uploadedAt: "2026-12-01T10:00:00Z", blockedStage: null,
      scans: { code: fact("passed"), image: fact("passed", 2) },
    }] });
    const view = render(<PocDetailPage pocId={4} section="overview" />);
    await screen.findByTestId("poc-detail");

    await waitFor(() => expect(screen.getByTestId("poc-running-last-scan")).toHaveTextContent("Last scan: nothing blocks · 2 notes"));
    expect(screen.getByTestId("poc-running-last-scan-link")).toHaveAttribute("href", "/pocs/4/revisions/3");
    expect(screen.getByTestId("poc-running-source")).toHaveTextContent("abc1234");

    view.rerender(<PocDetailPage pocId={4} section="deployments" />);
    expect(screen.getByTestId("poc-deployment-3-scans")).toHaveTextContent("Code ✓ · Image ✓ 2 notes");
  });

  it("Scans_ALiveRevisionWithoutAnImageReport_SaysSoOnRunning", async () => {
    const fact = (status: string) => ({ status, at: null, seconds: null, blocks: 0, notes: 0, lifted: 0 });
    getRevisions.mockResolvedValue({ revisions: [{
      number: 3, state: "built", digest: "sha256:" + "a".repeat(64), rolloutState: "healthy", rolloutAt: null, runId: "r-3",
      commitSha: "abc1234def", mayRollBack: false, current: true, uploadedAt: null, blockedStage: null,
      scans: { code: fact("passed"), image: fact("no-report") },
    }] });
    render(<PocDetailPage pocId={4} section="overview" />);

    await waitFor(() => expect(screen.getByTestId("poc-running-last-scan")).toHaveTextContent("Code ✓ · Image no scan report"));
    expect(screen.getByTestId("poc-running-last-scan")).not.toHaveTextContent("nothing blocks");
  });

  it("pocSectionOf_ReadsTheSectionFromTheAddress", () => {
    expect(pocSectionOf("/pocs/4")).toBe("overview");
    expect(pocSectionOf("/pocs/4/deployments")).toBe("deployments");
    expect(pocSectionOf("/pocs/4/general/")).toBe("general");
    for (const section of ["variables", "readiness", "people", "danger"]) expect(pocSectionOf(`/pocs/4/${section}`)).toBe(section);
    expect(pocSectionOf("/pocs/4/history")).toBe("overview");
    expect(pocSectionOf("/pocs/4/overview")).toBe("overview");
    expect(pocSectionOf(null)).toBe("overview");
    expect(pocSectionPath(4, "overview")).toBe("/pocs/4");
    expect(pocSectionPath(4, "danger")).toBe("/pocs/4/danger");
  });
});

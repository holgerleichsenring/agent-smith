import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { PocLifetime, PocList as PocListAnswer, PocRow } from "@/lib/pocsApi";
import { PocList } from "../PocList";
import { PocCard } from "../PocCard";
import { ShellScopeContext } from "@/components/shell/ShellScopeProvider";
import { runPath } from "@/lib/runPath";

// 2026-11-23-933da: the PoCs list — the empty state, the target strip with its settings link for config readers, the
// cards and the state pills that narrow them.

const TARGETS = [{ name: "main", sourceRepo: "github/poc-source", root: "pocs" }];

function poc(id: number, name: string, state: string, lastRunId: string | null = null, latestRevision: number | null = null): PocRow {
  return {
    id, name, title: name, address: name, project: "poc-ann", target: "main", host: `${name}.poc.example.internal`, state, ownerName: "Ann", lastRunId,
    latestRevision,
  };
}

function list(pocs: PocRow[], mayImport = true): PocListAnswer {
  return { pocs, mayImport, targets: TARGETS };
}

describe("PocList", () => {
  // 2026-12-02-7754: the PoC page sends the list here once Delete PoC's run deleted the PoC.
  it("PocList_AfterDeletePoc_SaysWhichPocWasDeleted", () => {
    render(<PocList list={list([poc(1, "shift-planner", "ready")])} showSettings deleted="Todo" />);
    expect(screen.getByTestId("pocs-deleted")).toHaveTextContent("Todo was deleted.");
  });

  it("PocList_WithoutADelete_ShowsNoNotice", () => {
    render(<PocList list={list([])} showSettings />);
    expect(screen.queryByTestId("pocs-deleted")).not.toBeInTheDocument();
  });

  it("PocList_NoPocs_ShowsTheEmptyStateAndTheTargetStrip", () => {
    render(<PocList list={list([])} showSettings />);
    expect(screen.getByTestId("pocs-empty")).toHaveTextContent("No PoCs yet");
    expect(screen.getByTestId("pocs-target-main")).toHaveTextContent("github/poc-source");
    expect(screen.getByTestId("pocs-target-main")).toHaveTextContent("pocs/");
    expect(screen.getByTestId("pocs-target-settings")).toHaveAttribute("href", "/config/settings/pocs");
    expect(screen.queryByTestId("pocs-pills")).not.toBeInTheDocument();
  });

  it("PocList_WithoutConfigRead_HidesTargetSettings", () => {
    render(<PocList list={list([])} showSettings={false} />);
    expect(screen.getByTestId("pocs-targets")).toBeInTheDocument();
    expect(screen.queryByTestId("pocs-target-settings")).not.toBeInTheDocument();
  });

  it("PocList_ImportButton_OpensTheImportPage_AndOnlyForWhoMayImport", () => {
    const view = render(<PocList list={list([])} showSettings />);
    expect(screen.getByTestId("pocs-import")).toHaveAttribute("href", "/pocs/import");
    expect(screen.getByTestId("pocs-import")).not.toHaveAttribute("aria-disabled");
    view.unmount();
    render(<PocList list={list([], false)} showSettings />);
    expect(screen.queryByTestId("pocs-import")).not.toBeInTheDocument();
  });

  it("PocList_Cards_ShowNameHostStateOwnerAndRun_AndPillsNarrowThem", () => {
    render(<PocList list={list([poc(1, "shift-planner", "ready", "r-9"), poc(2, "doc-search", "blocked")])} showSettings />);
    expect(screen.getByTestId("poc-card-1")).toHaveTextContent("shift-planner.poc.example.internal");
    expect(screen.getByTestId("poc-card-1")).toHaveTextContent("Ready");
    expect(screen.getByTestId("poc-card-1")).toHaveTextContent("by Ann");
    expect(screen.getByTestId("poc-card-1-run")).toHaveAttribute("href", "/jobs/r-9");
    expect(screen.queryByTestId("poc-card-1-url")).not.toBeInTheDocument(); // 2026-12-01-7cfbc: no url, the host is text
    // 2026-11-23-c81ed: the name links to the PoC's detail page.
    expect(screen.getByTestId("poc-card-1-detail")).toHaveAttribute("href", "/pocs/1");
    expect(screen.getByTestId("poc-card-1-detail")).toHaveTextContent("shift-planner");
    expect(screen.getByTestId("pocs-pill-all")).toHaveTextContent("2");

    fireEvent.click(screen.getByTestId("pocs-pill-blocked"));

    expect(screen.queryByTestId("poc-card-1")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-card-2")).toBeInTheDocument();
  });

  // 2026-11-23-933dc: a blocked PoC links to its latest revision, which says why; any other state does not.
  it("PocList_BlockedCard_LinksToItsLatestRevision", () => {
    render(<PocList list={list([poc(4, "doc-search", "blocked", "r-1", 3), poc(5, "shift-planner", "ready", null, 2)])} showSettings />);
    expect(screen.getByTestId("poc-card-4-why")).toHaveAttribute("href", "/pocs/4/revisions/3");
    expect(screen.getByTestId("poc-card-4-why")).toHaveTextContent("See why it is blocked");
    expect(screen.queryByTestId("poc-card-5-why")).not.toBeInTheDocument();
  });

  // 2026-11-23-c81ee: a card carries "Expires in N days" while the reminder window is open and "Expired" once it expired.
  it("PocList_LifetimeBadge_ExpiringAndExpired_NothingOtherwise", () => {
    const life = (over: Partial<PocLifetime>): PocLifetime => ({
      expiresAt: "2026-12-07T12:00:00Z", daysLeft: 13, windowOpen: false, expired: false, extensions: 0,
      ownerAllowance: 2, mayExtend: true, ...over,
    });
    render(<PocList list={list([
      { ...poc(1, "shift-planner", "ready"), lifetime: life({ windowOpen: true, daysLeft: 6 }) },
      { ...poc(2, "doc-search", "stopped"), lifetime: life({ expired: true, daysLeft: 0 }) },
      { ...poc(3, "todo", "ready"), lifetime: life({ daysLeft: 60 }) },
      poc(5, "old", "deleted"),
    ])} showSettings />);
    expect(screen.getByTestId("poc-card-1-lifetime")).toHaveTextContent("Expires in 6 days");
    expect(screen.getByTestId("poc-card-2-lifetime")).toHaveTextContent("Expired");
    expect(screen.getByTestId("poc-card-2-lifetime")).toHaveAttribute("data-lifetime", "expired");
    expect(screen.queryByTestId("poc-card-3-lifetime")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-card-5-lifetime")).not.toBeInTheDocument();
  });

  // 2026-12-01-7cfbc: a ready PoC's address opens it.
  it("PocCard_WithUrl_LinksTheAddress", () => {
    render(<PocCard poc={{ id: 7, name: "todo", title: "todo", address: "todo", project: "poc-ann", target: "main", host: "todo.poc.example.internal",
      state: "ready", ownerName: "Ann", lastRunId: null, latestRevision: 1, url: "https://todo.poc.example.internal" }} />);
    expect(screen.getByTestId("poc-card-7-url")).toHaveAttribute("href", "https://todo.poc.example.internal");
  });

  // 2026-12-01-82f2: a PoC maker sees no repositories or folders of the target.
  it("PocList_PocOnlyCaller_ShowsNoTargetStrip", () => {
    render(<ShellScopeContext.Provider value="pocs"><PocList list={list([])} showSettings={false} /></ShellScopeContext.Provider>);
    expect(screen.queryByTestId("pocs-target-main")).not.toBeInTheDocument();
  });

  // 2026-12-02-5301: the list says the state only — a failed last run shows no failure text on the card (the PoC's own
  // page says it), and the status line and the Last run link stay.
  it("PocCard_AFailedLastRun_ShowsNoFailureText_KeepsStatusAndLastRun", () => {
    const failed = { ...poc(5, "todo", "failed", "r-5"), lastFailure: { runId: "r-5", pipeline: "poc-deploy", sentence: "Cloning failed", at: "2026-12-01T10:00:00Z" } };
    const { container } = render(<PocCard poc={failed} />);
    expect(screen.queryByTestId("poc-card-5-failure")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-card-5-failure-steps")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-card-5")).not.toHaveTextContent("The last run failed");
    expect(screen.getByTestId("poc-card-5")).not.toHaveTextContent("Cloning failed");
    expect(screen.getByTestId("poc-card-5")).toHaveAttribute("data-state", "failed");
    expect(container.querySelector(".poc-state .poc-dot.bad")).not.toBeNull();
    expect(container.querySelector(".poc-state")).toHaveTextContent("Failed");
    expect(container.querySelector(".poc-state")).toHaveTextContent("by Ann");
    expect(screen.getByTestId("poc-card-5-run")).toHaveAttribute("href", runPath("r-5"));
  });

  // 2026-12-01-b518c: a card without a picture shows the built-in app icon, never the grey placeholder block.
  it("PocCard_WithoutAPicture_ShowsTheAppIcon_NoPlaceholder", () => {
    const { container } = render(<PocCard poc={poc(7, "plain", "ready")} />);
    expect(screen.getByTestId("poc-picture-7")).toHaveAttribute("data-picture", "icon");
    expect(screen.getByTestId("poc-app-icon")).toBeInTheDocument();
    expect(container.querySelector(".poc-shot")).toBeNull();
  });

  // 2026-12-01-9351b: a PoC the caller co-makes says so; one they own does not.
  it("PocCard_SharedWithYou_ShowsTheHint_OnlyThen", () => {
    const { rerender } = render(<PocCard poc={{ ...poc(9, "9-shared", "ready"), sharedWithYou: true }} />);
    expect(screen.getByTestId("poc-card-9-shared")).toHaveTextContent("Shared with you");
    rerender(<PocCard poc={poc(9, "9-shared", "ready")} />);
    expect(screen.queryByTestId("poc-card-9-shared")).toBeNull();
  });

  // 2026-12-01-b518d: the card names the PoC by its title, the technical key in small type beneath.
  it("PocCard_ShowsTheTitle_AndTheKeyBeneath", () => {
    render(<PocCard poc={{ ...poc(8, "8-shop", "ready"), title: "Shop", address: "shop" }} />);
    expect(screen.getByTestId("poc-card-8-detail")).toHaveTextContent("Shop");
    expect(screen.getByTestId("poc-card-8-key")).toHaveTextContent("8-shop");
  });
});

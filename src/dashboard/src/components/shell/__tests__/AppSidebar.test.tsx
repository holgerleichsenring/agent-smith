import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { HubConnectionState } from "@microsoft/signalr";
import type { OverviewSnapshot, RunSnapshot } from "@/types/hub-events";
import type { TicketListView } from "@/types/tickets";
import { list } from "@/components/tickets/__tests__/ticketFixtures";

// 2026-11-16-0440c: the flat sidebar — every destination, the counts from the same reads the
// pages render, the item the URL marks, collapsing to icons, and the Recent group.

const hoisted = vi.hoisted(() => ({
  pathname: "/",
  push: vi.fn(),
  overview: null as OverviewSnapshot | null,
  tickets: null as TicketListView | null,
  prs: vi.fn(),
  seriesCount: vi.fn(),
}));
vi.mock("next/navigation", () => ({
  usePathname: () => hoisted.pathname,
  useRouter: () => ({ push: hoisted.push }),
}));
vi.mock("@/hooks/useJobsHub", () => ({
  useJobsHub: () => ({ client: {}, connectionState: HubConnectionState.Connected, overview: hoisted.overview, systemActivity: null }),
}));
const holds = vi.hoisted(() => ({ admin: false }));
vi.mock("@/hooks/useHoldsAdmin", () => ({ useHoldsAdmin: () => holds.admin }));
vi.mock("@/lib/tickets/TicketListProvider", () => ({ useTicketList: () => ({ list: hoisted.tickets }) }));
vi.mock("@/lib/pullRequestsApi", () => ({ fetchPullRequests: (...a: unknown[]) => hoisted.prs(...a) }));
vi.mock("@/lib/seriesRunsApi", () => ({ fetchSeriesRunCount: (...a: unknown[]) => hoisted.seriesCount(...a) }));
// 2026-11-23-933da: GET /api/pocs (off unless a case turns it on) and the known identity (unknown unless set).
const access = vi.hoisted(() => ({ pocs: vi.fn(), identity: null as import("@/lib/identityApi").CallerIdentity | null }));
vi.mock("@/lib/pocsApi", () => ({ fetchPocs: (...a: unknown[]) => access.pocs(...a) }));
vi.mock("@/hooks/useKnownIdentity", () => ({ useKnownIdentity: () => access.identity }));

import { AppSidebar } from "../AppSidebar";
import { InstallationThemeContext } from "../InstallationThemeProvider";
import type { ThemeAnswer } from "@/lib/installationTheme";
import { TicketBucketFilterProvider } from "@/lib/TicketBucketFilter";
import { RunBucketFilterProvider } from "@/lib/RunBucketFilter";
import { chooseShowSystemRuns, resetShowSystemRuns } from "@/lib/runs/showSystemRuns";

function snap(runId: string, status: string): RunSnapshot {
  return {
    runId, pipeline: "fix-bug", trigger: "ticket", repos: ["server"], status,
    prUrl: null, summary: null, startedAt: "2026-07-17T10:00:00Z", finishedAt: null,
    sandboxes: 1, stepIndex: 2, stepName: null, totalSteps: 5, lastEventType: null,
    costUsd: 0, llmCalls: 0, ticketId: null, ticketTitle: null, agentName: null, cancelRequested: false,
  };
}

// This jsdom build ships no localStorage; a Map stands in for it.
function stubStorage(): void {
  const backing = new Map<string, string>();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (k: string) => backing.get(k) ?? null,
      setItem: (k: string, v: string) => void backing.set(k, v),
      removeItem: (k: string) => void backing.delete(k),
      clear: () => backing.clear(),
    },
  });
}

function renderAt(pathname: string, search = "", theme: ThemeAnswer | null = null) {
  hoisted.pathname = pathname;
  window.history.replaceState(null, "", `${pathname}${search}`);
  return render(
    <InstallationThemeContext.Provider value={theme}>
      <RunBucketFilterProvider>
        <TicketBucketFilterProvider>
          <AppSidebar />
        </TicketBucketFilterProvider>
      </RunBucketFilterProvider>
    </InstallationThemeContext.Provider>,
  );
}

// 2026-12-03-2ab4c: an installation theme of a made-up brand.
function theme(over: Partial<ThemeAnswer> = {}): ThemeAnswer {
  return {
    active: true, productName: "Fleet Console", subtitle: "Delivery automation", sidebar: "neutral",
    variants: { dark: { colors: {}, brandSidebar: null } }, fontFamily: null, radiusPx: null, hasLogo: true,
    version: "0123456789abcdef", ...over,
  };
}

beforeEach(() => {
  stubStorage();
  resetShowSystemRuns();
  hoisted.push.mockReset();
  hoisted.overview = { active: [snap("r-1", "running"), snap("r-2", "queued")], recent: [snap("r-3", "success")], systemActivity: null };
  hoisted.tickets = list([], { needsYou: 3, working: 2, done: 7 });
  hoisted.prs.mockReset().mockResolvedValue([{ status: "opened" }, { status: "opened" }, { status: "merged" }]);
  hoisted.seriesCount.mockReset().mockResolvedValue({ running: 4 });
  access.pocs.mockReset().mockResolvedValue({ status: "off" });
  access.identity = null;
});

describe("AppSidebar", () => {
  it("Sidebar_EveryDestination_InTheApprovedOrder", () => {
    renderAt("/");
    const hrefs = [...screen.getByTestId("app-sidebar").querySelectorAll("a[href]")].map((a) => a.getAttribute("href"));
    expect(hrefs).toEqual(["/", "/", "/spec-dialog", "/series", "/tickets?bucket=needs-you", "/tickets", "/runs", "/pull-requests", "/deployments", "/overview", "/delivery"]);
    expect(screen.getByTestId("sidebar-group-Insight")).toBeInTheDocument();
    expect(screen.queryByTestId("sidebar-group-Recent")).not.toBeInTheDocument();
  });

  // 2026-11-23-933da + 8df6a: PoCs shows when GET /api/pocs answers 200; the order is Pull requests, Deployments, PoCs.
  it("Sidebar_PocsOn_OrdersPullRequestsDeploymentsPocs", async () => {
    access.pocs.mockResolvedValue({ status: "on", list: { pocs: [], mayImport: false, targets: [] } });
    renderAt("/pocs");
    expect(await screen.findByTestId("sidebar-pocs")).toHaveAttribute("aria-current", "page");
    const hrefs = [...screen.getByTestId("app-sidebar").querySelectorAll("a[href]")].map((a) => a.getAttribute("href"));
    const at = hrefs.indexOf("/pull-requests");
    expect(hrefs.slice(at, at + 3)).toEqual(["/pull-requests", "/deployments", "/pocs"]);
  });

  // 2026-11-23-933da: a known PoC-only caller sees PoCs alone — no New work, no Recent, no Insight.
  it("Sidebar_PocOnlyCaller_SeesOnlyPocs", async () => {
    access.pocs.mockResolvedValue({ status: "on", list: { pocs: [], mayImport: true, targets: [] } });
    access.identity = {
      authenticated: true, subject: "ann", issuer: "i", roleClaim: "roles", groupClaim: "groups",
      roleClaimValues: [], groupClaimValues: [], roles: ["poc"], permissions: ["pocs.read", "pocs.write", "identity.read"],
      findings: [], projectPermissions: { "poc-ann": ["runs.read"] },
    };
    renderAt("/pocs");
    await screen.findByTestId("sidebar-pocs");
    const hrefs = [...screen.getByTestId("app-sidebar").querySelectorAll("a[href]")].map((a) => a.getAttribute("href"));
    expect(hrefs).toEqual(["/", "/pocs"]); // the brand's way home, then PoCs
    expect(screen.queryByTestId("sidebar-new-work")).not.toBeInTheDocument();
    expect(screen.queryByTestId("sidebar-group-Insight")).not.toBeInTheDocument();
  });

  // 2026-11-23-8df6a
  it("Sidebar_Deployments_SitsRightAfterPullRequests_AndIsActiveUnderItsPath", () => {
    renderAt("/deployments", "?days=30");
    const hrefs = [...screen.getByTestId("app-sidebar").querySelectorAll("a[href]")].map((a) => a.getAttribute("href"));
    expect(hrefs[hrefs.indexOf("/pull-requests") + 1]).toBe("/deployments");
    expect(screen.getByTestId("sidebar-deployments")).toHaveAttribute("aria-current", "page");
    expect(screen.getByTestId("sidebar-deployments")).toHaveTextContent("Deployments");
    expect(screen.getByTestId("sidebar-pull-requests")).not.toHaveAttribute("aria-current");
  });

  it("Sidebar_Counts_ComeFromTheTicketListTheHubAndThePullRequests", async () => {
    renderAt("/");
    expect(screen.getByTestId("sidebar-your-move-count")).toHaveTextContent("3");
    expect(screen.getByTestId("sidebar-your-move-count").className).toContain("hot");
    expect(screen.getByTestId("sidebar-tickets-count")).toHaveTextContent("12");
    expect(screen.getByTestId("sidebar-runs-count")).toHaveTextContent("2");
    expect(await screen.findByTestId("sidebar-pull-requests-count")).toHaveTextContent("2");
  });

  // 2026-11-24-35ff: the Runs count follows the list's system-runs toggle, so the two agree.
  it("Sidebar_RunsCount_LeavesOutSystemRunsUntilTheToggleShowsThem", () => {
    hoisted.overview = {
      active: [snap("r-1", "running"), { ...snap("r-beat", "running"), pipeline: "series-run", system: true }],
      recent: [], systemActivity: null,
    };
    renderAt("/");
    expect(screen.getByTestId("sidebar-runs-count")).toHaveTextContent("1");
    act(() => chooseShowSystemRuns(true));
    expect(screen.getByTestId("sidebar-runs-count")).toHaveTextContent("2");
  });

  // 2026-11-23-31dcc: Series sits directly below Work it out, counts the running series and is marked under /series.
  it("Sidebar_Series_CountsTheRunningSeries_AndIsActiveUnderSeries", async () => {
    const list = renderAt("/series");
    expect(await screen.findByTestId("sidebar-series-count")).toHaveTextContent("4");
    expect(screen.getByTestId("sidebar-series")).toHaveAttribute("aria-current", "page");
    list.unmount();

    renderAt("/series/sr-1");
    expect(screen.getByTestId("sidebar-series")).toHaveAttribute("aria-current", "page");
    await waitFor(() => expect(hoisted.seriesCount).toHaveBeenCalledTimes(2)); // read again on the page change
    expect(screen.getByTestId("sidebar-work-it-out")).not.toHaveAttribute("aria-current");
  });

  // 2026-11-17-d6fbe: restored from the deleted AppRail suite — only a non-zero waiting count is hot; zero stays calm,
  // and a count that asks for no answer (Tickets) is never hot.
  it("Sidebar_YourMoveZero_StaysCalm_AndTicketsIsNeverHot", () => {
    hoisted.tickets = list([], { needsYou: 0, working: 2 });
    renderAt("/");
    expect(screen.getByTestId("sidebar-your-move-count")).toHaveTextContent("0");
    expect(screen.getByTestId("sidebar-your-move-count").className).not.toContain("hot");
    expect(screen.getByTestId("sidebar-tickets-count").className).not.toContain("hot");
  });

  // 2026-11-23-31dcg: Your move counts the holds the server counted — an admin's also the admin holds.
  it("Sidebar_YourMove_AddsTheAdminHolds_OnlyForAnAdmin", () => {
    hoisted.tickets = list([], { needsYou: 3, adminHolds: 2, stuck: 2 });
    holds.admin = false;
    const plain = renderAt("/");
    expect(screen.getByTestId("sidebar-your-move-count")).toHaveTextContent("3");
    plain.unmount();
    holds.admin = true;
    renderAt("/");
    expect(screen.getByTestId("sidebar-your-move-count")).toHaveTextContent("5");
    holds.admin = false;
  });

  // 2026-11-23-31dci: System → Needs attention's count sits on System in the profile menu, for an admin only.
  it("Sidebar_SystemCountsTheAdminHolds_OnlyForAnAdmin", () => {
    hoisted.tickets = list([], { needsYou: 0, adminHolds: 2, stuck: 2 });
    holds.admin = true;
    const admin = renderAt("/");
    expect(screen.getByTestId("profile-attention-dot")).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("profile-button"));
    expect(screen.getByTestId("profile-system-count")).toHaveTextContent("2");
    expect(screen.getByTestId("profile-system-count").className).toContain("hot");
    admin.unmount();
    holds.admin = false;
    renderAt("/");
    expect(screen.queryByTestId("profile-attention-dot")).not.toBeInTheDocument();
    fireEvent.click(screen.getByTestId("profile-button"));
    expect(screen.queryByTestId("profile-system-count")).not.toBeInTheDocument();
  });

  it("Sidebar_UnknownCounts_ShowNoNumber", () => {
    hoisted.tickets = null;
    hoisted.overview = null;
    hoisted.prs.mockRejectedValue(new Error("down"));
    renderAt("/");
    expect(screen.queryByTestId("sidebar-your-move-count")).not.toBeInTheDocument();
    expect(screen.queryByTestId("sidebar-runs-count")).not.toBeInTheDocument();
  });

  it("Sidebar_YourMove_IsMarkedOnTheNeedsYouBucket_AndTicketsElsewhereUnderTickets", () => {
    const view = renderAt("/tickets", "?bucket=needs-you");
    expect(screen.getByTestId("sidebar-your-move")).toHaveAttribute("aria-current", "page");
    expect(screen.getByTestId("sidebar-tickets")).not.toHaveAttribute("aria-current");
    view.unmount();

    renderAt("/tickets/shop/101");
    expect(screen.getByTestId("sidebar-tickets")).toHaveAttribute("aria-current", "page");
    expect(screen.getByTestId("sidebar-your-move")).not.toHaveAttribute("aria-current");
  });

  it("Sidebar_RunsIsMarkedOnTheRunsListAndARun_NewWorkOnWorkItOut", () => {
    const list = renderAt("/runs");
    expect(screen.getByTestId("sidebar-runs")).toHaveAttribute("aria-current", "page");
    list.unmount();
    // 2026-11-17-d6fba: / is the input page, not the runs list.
    const home = renderAt("/");
    expect(screen.getByTestId("sidebar-runs")).not.toHaveAttribute("aria-current");
    home.unmount();
    const view = renderAt("/jobs/2026-08-17T21-30-46-a98c");
    expect(screen.getByTestId("sidebar-runs")).toHaveAttribute("aria-current", "page");
    view.unmount();
    const dialog = renderAt("/spec-dialog/conversations");
    expect(screen.getByTestId("sidebar-work-it-out")).toHaveAttribute("aria-current", "page");
    expect(screen.getByTestId("sidebar-new-work")).not.toHaveAttribute("aria-current");
    expect(screen.getByTestId("sidebar-runs")).not.toHaveAttribute("aria-current");
    dialog.unmount();
    // 2026-11-18-73ca: + is new work on home's composer, and the brand leads home too.
    renderAt("/");
    expect(screen.getByTestId("sidebar-new-work")).toHaveAttribute("aria-current", "page");
    expect(screen.getByTestId("sidebar-new-work")).toHaveAttribute("href", "/");
    expect(screen.getByTestId("sidebar-home")).toHaveAttribute("href", "/");
  });

  // 2026-11-30-a950: the top of the sidebar is the codeably.ai wordmark; collapsed, the icon alone.
  it("Sidebar_Brand_IsTheWordmark_AndCollapsedTheIconAlone", () => {
    renderAt("/overview");
    expect(screen.getByTestId("sidebar-wordmark")).toHaveTextContent(/^codeably\.ai$/);
    expect(screen.getByTestId("sidebar-wordmark").querySelector(".wm-ably")).toHaveTextContent("ably");
    expect(screen.queryByText("Agent Smith")).toBeNull();
    fireEvent.click(screen.getByTestId("sidebar-toggle"));
    expect(screen.queryByTestId("sidebar-wordmark")).toBeNull();
    expect(screen.getByTestId("sidebar-home").querySelector("svg.sb-brand-icon")).not.toBeNull();
  });

  // 2026-12-03-2ab4c: a theme names the product — logo, name, subtitle — and the foot says what it runs on.
  it("Sidebar_ActiveTheme_ShowsLogoNameSubtitle_AndPoweredByLinkingCodeably", () => {
    renderAt("/overview", "", theme());
    expect(screen.queryByTestId("sidebar-wordmark")).toBeNull();
    expect(screen.getByTestId("sidebar-theme-logo").querySelector("img")).toHaveAttribute("src", "/api/theme/logo?v=0123456789abcdef");
    // Operator feedback: a logo gets no brand tile behind it — a brand-coloured logo would vanish into it.
    expect(screen.getByTestId("sidebar-theme-logo")).toHaveClass("has-image");
    expect(screen.getByTestId("sidebar-theme-name")).toHaveTextContent("Fleet Console");
    expect(screen.getByTestId("sidebar-theme-subtitle")).toHaveTextContent("Delivery automation");
    expect(screen.getByTestId("sidebar-powered-by")).toHaveTextContent("powered by codeably.ai");
    expect(screen.getByTestId("sidebar-powered-by-link")).toHaveAttribute("href", "https://codeably.ai");
    expect(screen.getByTestId("app-sidebar")).not.toHaveClass("brand");
  });

  it("Sidebar_ActiveTheme_Collapsed_ShowsTheLogoAlone_AndTheMarkWithTheSameLink", () => {
    renderAt("/overview", "", theme({ hasLogo: false }));
    fireEvent.click(screen.getByTestId("sidebar-toggle"));
    expect(screen.getByTestId("sidebar-theme-logo")).toHaveTextContent("F");
    expect(screen.getByTestId("sidebar-theme-logo")).not.toHaveClass("has-image");
    expect(screen.queryByTestId("sidebar-theme-name")).toBeNull();
    expect(screen.queryByTestId("sidebar-powered-by-link")).toBeNull();
    const mark = screen.getByTestId("sidebar-powered-by-mark");
    expect(mark).toHaveAttribute("href", "https://codeably.ai");
    expect(mark).toHaveAttribute("aria-label", "powered by codeably.ai");
  });

  it("Sidebar_NoTheme_KeepsTheWordmark_AndNoPoweredByLine", () => {
    renderAt("/overview");
    expect(screen.getByTestId("sidebar-wordmark")).toBeInTheDocument();
    expect(screen.queryByTestId("sidebar-powered-by")).toBeNull();
    expect(screen.getByTestId("app-sidebar")).not.toHaveClass("brand");
  });

  it("Sidebar_BrandSidebarTheme_SetsTheBrandClass", () => {
    renderAt("/overview", "", theme({ sidebar: "brand" }));
    expect(screen.getByTestId("app-sidebar")).toHaveClass("app-sidebar", "brand");
  });

  // 2026-12-04-ffcb: a wordmark logo (2:1 or wider) is the brand row itself; the name does not repeat beside it.
  function stubLogoSize(width: number, height: number) {
    class SizedImage {
      naturalWidth = width;
      naturalHeight = height;
      onload: (() => void) | null = null;
      set src(_: string) { queueMicrotask(() => this.onload?.()); }
    }
    vi.stubGlobal("Image", SizedImage);
  }

  it("Sidebar_WideLogo_FillsTheBrandRow_WithoutTheName", async () => {
    stubLogoSize(1355, 319);
    renderAt("/overview", "", theme());
    const wide = await screen.findByTestId("sidebar-theme-logo-wide");
    expect(wide.querySelector("img")).toHaveAttribute("src", "/api/theme/logo?v=0123456789abcdef");
    expect(wide.querySelector("img")).toHaveAttribute("alt", "Fleet Console");
    expect(screen.queryByTestId("sidebar-theme-name")).toBeNull();
    expect(screen.getByTestId("sidebar-theme-logo")).toHaveClass("sb-logo-initial");
    vi.unstubAllGlobals();
  });

  it("Sidebar_WideLogo_Collapsed_ShowsTheInitialTile", async () => {
    stubLogoSize(1355, 319);
    renderAt("/overview", "", theme());
    await screen.findByTestId("sidebar-theme-logo-wide");
    fireEvent.click(screen.getByTestId("sidebar-toggle"));
    expect(screen.queryByTestId("sidebar-theme-logo-wide")).toBeNull();
    expect(screen.getByTestId("sidebar-theme-logo")).toHaveTextContent("F");
    expect(screen.getByTestId("sidebar-theme-logo").querySelector("img")).toBeNull();
    vi.unstubAllGlobals();
  });

  it("Sidebar_SquareLogo_KeepsTheTileAndTheName", async () => {
    stubLogoSize(64, 64);
    renderAt("/overview", "", theme());
    await act(async () => { await Promise.resolve(); });
    expect(screen.queryByTestId("sidebar-theme-logo-wide")).toBeNull();
    expect(screen.getByTestId("sidebar-theme-logo")).toHaveClass("has-image");
    expect(screen.getByTestId("sidebar-theme-name")).toHaveTextContent("Fleet Console");
    vi.unstubAllGlobals();
  });

  it("Sidebar_YourMoveFromAnotherPage_NavigatesToTheNeedsYouBucket", () => {
    renderAt("/overview");
    fireEvent.click(screen.getByTestId("sidebar-your-move"));
    expect(hoisted.push).toHaveBeenCalledWith("/tickets?bucket=needs-you");
  });

  it("Sidebar_Collapse_ShowsIconsOnly_AndIsRemembered", () => {
    const view = renderAt("/");
    fireEvent.click(screen.getByTestId("sidebar-toggle"));
    expect(screen.getByTestId("app-sidebar")).toHaveAttribute("data-collapsed", "true");
    expect(screen.getByTestId("sidebar-tickets")).toHaveAttribute("aria-label", "Tickets");
    expect(screen.queryByTestId("sidebar-tickets-count")).not.toBeInTheDocument();
    expect(screen.getByTestId("sidebar-your-move-dot")).toBeInTheDocument();
    view.unmount();

    renderAt("/");
    expect(screen.getByTestId("app-sidebar")).toHaveAttribute("data-collapsed", "true");
  });

  // 2026-11-17-8d1ca: a ticket page has its own section bar, so the sidebar beside it shows icons only.
  it("Sidebar_OnATicketPage_ShowsIconsOnly_WithoutTheToggle", () => {
    renderAt("/tickets/shop/101");
    expect(screen.getByTestId("app-sidebar")).toHaveAttribute("data-collapsed", "true");
    expect(screen.queryByTestId("sidebar-toggle")).toBeNull();
  });

  // 2026-11-17-d762a: Work it out's conversations are its own bar, so the sidebar beside it shows icons only too.
  it("Sidebar_OnWorkItOut_ShowsIconsOnly_WithoutTheToggle", () => {
    renderAt("/spec-dialog");
    expect(screen.getByTestId("app-sidebar")).toHaveAttribute("data-collapsed", "true");
    expect(screen.queryByTestId("sidebar-toggle")).toBeNull();
  });

  it("Sidebar_Recent_ListsTheTicketAndRunPagesOpened_NewestFirst", async () => {
    const first = renderAt("/tickets/shop/GH-101");
    first.unmount();
    renderAt("/jobs/2026-08-17T21-30-46-a98c");

    await waitFor(() => expect(screen.getByTestId("sidebar-group-Recent")).toBeInTheDocument());
    const recent = [...screen.getByTestId("app-sidebar").querySelectorAll("a[data-testid^='sidebar-recent-']")];
    expect(recent.map((a) => a.textContent)).toEqual(["Run a98c", "GH-101 · shop"]);
    expect(recent[1]).toHaveAttribute("href", "/tickets/shop/GH-101");
  });

  it("Sidebar_NoSettingsItems_TheyLiveBehindTheProfile", async () => {
    renderAt("/");
    const sidebar = screen.getByTestId("app-sidebar");
    expect(sidebar.querySelector("a[href^='/config']")).toBeNull();
    expect(sidebar.querySelector("a[href^='/system']")).toBeNull();
    await act(async () => fireEvent.click(screen.getByTestId("profile-button")));
    expect(screen.getByTestId("profile-settings")).toHaveAttribute("href", "/config");
  });
});

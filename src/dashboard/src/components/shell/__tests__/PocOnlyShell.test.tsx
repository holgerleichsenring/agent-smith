import { fireEvent, render, renderHook, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { ShellScope } from "@/lib/shellScope";

// 2026-12-01-7cfbb: a PoC-only caller's shell — the profile menu without the settings and the connection status, the
// top bar empty, and none of the global reads (ticket list, config catalog and changes, PR and series counts, runs).

const hoisted = vi.hoisted(() => ({
  scope: "pocs" as ShellScope,
  tickets: vi.fn(), changes: vi.fn(), trackers: vi.fn(), prs: vi.fn(), series: vi.fn(), runs: vi.fn(),
}));
vi.mock("@/hooks/useShellScope", () => ({ useShellScope: () => hoisted.scope }));
vi.mock("next/navigation", () => ({ useRouter: () => ({ push: vi.fn() }), usePathname: () => "/pocs" }));
vi.mock("@/lib/ticketsApi", () => ({ fetchTickets: () => hoisted.tickets() }));
vi.mock("@/lib/pullRequestsApi", () => ({ fetchPullRequests: () => hoisted.prs() }));
vi.mock("@/lib/seriesRunsApi", () => ({ fetchSeriesRunCount: () => hoisted.series() }));
vi.mock("@/lib/runsApi", async (original) => ({ ...(await original<object>()), fetchRuns: () => hoisted.runs() }));
vi.mock("@/lib/configApi", () => {
  const client = (list: () => unknown) => ({ list, create: vi.fn(), update: vi.fn(), remove: vi.fn() });
  const none = () => Promise.resolve([]);
  return {
    agentsApi: client(none), trackersApi: client(() => hoisted.trackers()), connectionsApi: client(none),
    reposApi: client(none), projectsApi: client(none), mcpServersApi: client(none), designSourcesApi: client(none),
    secretsApi: client(none), fetchChanges: () => hoisted.changes(), fetchInheritedSandbox: () => Promise.resolve(null),
  };
});

import { ProfileMenu } from "../ProfileMenu";
import { AppTopBar } from "../AppTopBar";
import { TicketListProvider } from "@/lib/tickets/TicketListProvider";
import { ConfigCatalogProvider } from "@/components/config/ConfigCatalogProvider";
import { useOpenPrCount } from "@/hooks/useOpenPrCount";
import { useSeriesRunCount } from "@/hooks/useSeriesRunCount";
import { useJobsHub } from "@/hooks/useJobsHub";

beforeEach(() => {
  hoisted.scope = "pocs";
  for (const read of [hoisted.tickets, hoisted.changes, hoisted.trackers, hoisted.prs, hoisted.series, hoisted.runs])
    read.mockReset().mockReturnValue(new Promise(() => {}));
});

describe("the PoC-only shell", () => {
  it("ProfileMenu_PocsScope_HasNoSettingsAndNoConnectionStatus", () => {
    render(<ProfileMenu collapsed={false} />);
    expect(screen.queryByTestId("profile-connection")).toBeNull();
    expect(screen.getByTestId("profile-status")).not.toHaveTextContent(/offline|connected/i);
    fireEvent.click(screen.getByTestId("profile-button"));
    for (const id of ["settings", "access", "installation", "system"])
      expect(screen.queryByTestId(`profile-${id}`)).toBeNull();
    expect(screen.getByTestId("profile-language")).toBeInTheDocument();
  });

  it("ProfileMenu_FullScope_KeepsTheSettings", () => {
    hoisted.scope = "full";
    render(<ProfileMenu collapsed={false} />);
    fireEvent.click(screen.getByTestId("profile-button"));
    expect(screen.getByTestId("profile-access")).toBeInTheDocument();
  });

  it("AppTopBar_PocsScope_HasNoSearchAndNoBell", () => {
    render(<AppTopBar />);
    expect(screen.getByTestId("app-topbar")).toBeEmptyDOMElement();
  });

  it("Providers_PocsScope_ReadNothing_FullScopeReads", () => {
    const tree = () => <ConfigCatalogProvider><TicketListProvider><p /></TicketListProvider></ConfigCatalogProvider>;
    const view = render(tree());
    for (const read of [hoisted.tickets, hoisted.changes, hoisted.trackers]) expect(read).not.toHaveBeenCalled();
    view.unmount();
    hoisted.scope = "full";
    render(tree());
    for (const read of [hoisted.tickets, hoisted.changes, hoisted.trackers]) expect(read).toHaveBeenCalled();
  });

  it("CountHooks_Disabled_ReadNothing_EnabledRead", () => {
    renderHook(() => [useOpenPrCount(false), useSeriesRunCount("/pocs", false), useJobsHub(false)]);
    for (const read of [hoisted.prs, hoisted.series, hoisted.runs]) expect(read).not.toHaveBeenCalled();
    renderHook(() => [useOpenPrCount(), useSeriesRunCount("/pocs"), useJobsHub()]);
    for (const read of [hoisted.prs, hoisted.series, hoisted.runs]) expect(read).toHaveBeenCalled();
  });
});

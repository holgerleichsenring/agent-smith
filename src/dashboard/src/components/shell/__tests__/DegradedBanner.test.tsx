import { act, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { DegradedBanner } from "../DegradedBanner";
import { ShellScopeContext } from "../ShellScopeProvider";
import type { StartupFindings } from "@/lib/findingsApi";

// p0391a: the banner is the operator-visible half of "the server always starts" — a
// degraded server must say what is down without anyone reading container logs.
const findingsRequest = vi.fn();
vi.mock("@/lib/findingsApi", () => ({
  fetchFindings: () => findingsRequest(),
}));

// 2026-12-02-b4ac: the hub the banner follows the server over.
const { findingsChanged, subscribeOverview, hub } = vi.hoisted(() => {
  const findingsChanged = new Set<() => void>();
  const subscribeOverview = vi.fn(() => Promise.resolve(() => Promise.resolve()));
  const hub = {
    findingsChanged: { add: (l: () => void) => (findingsChanged.add(l), () => findingsChanged.delete(l)) },
    connectionState: { add: () => () => {} },
    state: () => "Connected",
    subscribeOverview,
  };
  return { findingsChanged, subscribeOverview, hub };
});
vi.mock("@/lib/JobsHubClient", () => ({ getJobsHubClient: () => hub }));

const findings = (over: Partial<StartupFindings> = {}): StartupFindings => ({
  degraded: true,
  blocking: 1,
  advisory: 0,
  findings: [
    {
      subsystem: "configuration",
      severity: "blocking",
      reason: "needs_clarification_status is not set",
      project: "alpha",
      trigger: "github_trigger",
      field: "needs_clarification_status",
    },
  ],
  ...over,
});

describe("DegradedBanner", () => {
  // Braces matter: a beforeEach that RETURNS the mock hands vitest the mock itself as
  // the teardown hook, which then calls it after the test.
  beforeEach(() => {
    findingsRequest.mockReset();
    subscribeOverview.mockClear();
  });

  it("names the unit and the reason of every blocking finding", async () => {
    findingsRequest.mockResolvedValue(findings());

    render(<DegradedBanner />);

    const banner = await screen.findByTestId("degraded-banner");
    expect(banner).toHaveTextContent("configuration / alpha / github_trigger");
    expect(banner).toHaveTextContent("needs_clarification_status is not set");
  });

  it("renders nothing when nothing is wrong", async () => {
    findingsRequest.mockResolvedValue(
      findings({ degraded: false, blocking: 0, findings: [] }),
    );

    render(<DegradedBanner />);

    await waitFor(() => expect(findingsRequest).toHaveBeenCalled());
    expect(screen.queryByTestId("degraded-banner")).toBeNull();
  });

  it("renders nothing when the findings endpoint cannot be reached", async () => {
    findingsRequest.mockImplementation(() => {
      throw new Error("HTTP 500");
    });

    render(<DegradedBanner />);

    await waitFor(() => expect(findingsRequest).toHaveBeenCalled());
    expect(screen.queryByTestId("degraded-banner")).toBeNull();
  });

  // 2026-12-01-82f2: a PoC-only caller is not shown the server's health.
  it("a PoC-only caller sees no banner on a degraded server", async () => {
    findingsRequest.mockResolvedValue(findings());

    render(<ShellScopeContext.Provider value="pocs"><DegradedBanner /></ShellScopeContext.Provider>);

    await waitFor(() => expect(findingsRequest).toHaveBeenCalled());
    expect(screen.queryByTestId("degraded-banner")).not.toBeInTheDocument();
    expect(subscribeOverview).not.toHaveBeenCalled();
  });

  // 2026-12-02-b4ac: the operator's report — the authority answered again, the server lifted the finding,
  // and the banner stayed until a reload. A lifted finding goes the moment the server says so.
  it("a lifted finding goes as soon as the server says the findings changed", async () => {
    findingsRequest.mockResolvedValueOnce(findings()).mockResolvedValue(
      findings({ degraded: false, blocking: 0, findings: [] }),
    );
    render(<DegradedBanner />);
    await screen.findByTestId("degraded-banner");

    act(() => findingsChanged.forEach((listener) => listener()));

    await waitFor(() => expect(screen.queryByTestId("degraded-banner")).toBeNull());
    expect(findingsRequest).toHaveBeenCalledTimes(2);
  });
});

import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { HubConnectionState } from "@microsoft/signalr";
import type { JobsHubClient } from "@/lib/JobsHubClient";
import type { StartupFindings } from "@/lib/findingsApi";

function makeSubject<T>() {
  const listeners = new Set<(value: T) => void>();
  return {
    add(listener: (value: T) => void) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    emit(value: T) {
      for (const listener of listeners) listener(value);
    },
  };
}

// 2026-12-02-b4ac: the findings follow the server. A FindingsChanged nudge reads them again at once, and so
// does a hub that connects again after a drop (a restarted server); the 30 s read stays for what the hub
// cannot carry.

const fetchFindings = vi.hoisted(() => vi.fn());
vi.mock("@/lib/findingsApi", () => ({ fetchFindings: (...args: unknown[]) => fetchFindings(...args) }));

const { useFindings } = await import("../useFindings");

const degraded: StartupFindings = {
  degraded: true,
  blocking: 1,
  advisory: 0,
  findings: [{
    subsystem: "auth", severity: "blocking", reason: "cannot reach the token authority",
    project: null, trigger: null, field: "authority",
  }],
};
const clean: StartupFindings = { degraded: false, blocking: 0, advisory: 0, findings: [] };

function fakeHub() {
  const subscribeOverview = vi.fn(() => Promise.resolve(() => Promise.resolve()));
  const hub = {
    findingsChanged: makeSubject<void>(),
    connectionState: makeSubject<HubConnectionState>(),
    state: () => HubConnectionState.Connected,
    subscribeOverview,
  };
  return { hub, subscribeOverview, client: hub as unknown as JobsHubClient };
}

const wait = (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms));

beforeEach(() => {
  vi.useFakeTimers();
  fetchFindings.mockReset().mockResolvedValueOnce(degraded).mockResolvedValue(clean);
});
afterEach(() => vi.useRealTimers());

describe("useFindings", () => {
  it("FindingsChanged_ReadsAgainAtOnce", async () => {
    const { hub, client } = fakeHub();
    const { result } = renderHook(() => useFindings(true, client));
    await wait(0);
    expect(result.current?.degraded).toBe(true);

    act(() => hub.findingsChanged.emit(undefined));
    await wait(0);

    expect(fetchFindings).toHaveBeenCalledTimes(2);
    expect(result.current?.degraded).toBe(false);
  });

  it("AReconnectAfterADrop_ReadsAgainAtOnce", async () => {
    const { hub, client } = fakeHub();
    renderHook(() => useFindings(true, client));
    await wait(0);

    act(() => hub.connectionState.emit(HubConnectionState.Reconnecting));
    act(() => hub.connectionState.emit(HubConnectionState.Connected));
    await wait(0);

    expect(fetchFindings).toHaveBeenCalledTimes(2);
  });

  it("NotLive_JoinsNoGroupAndStillReadsOnTheTimer", async () => {
    const { hub, subscribeOverview, client } = fakeHub();
    const { result } = renderHook(() => useFindings(false, client));
    await wait(0);

    act(() => hub.findingsChanged.emit(undefined));
    await wait(0);
    expect(subscribeOverview).not.toHaveBeenCalled();
    expect(fetchFindings).toHaveBeenCalledTimes(1);

    await wait(30_000);
    expect(result.current?.degraded).toBe(false);
  });
});

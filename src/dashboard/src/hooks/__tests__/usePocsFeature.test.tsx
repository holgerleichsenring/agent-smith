import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { announceSettingSaved } from "@/lib/settingSaved";
import { usePocsFeature } from "../usePocsFeature";

// 2026-12-01-7d26: turning PoCs on in the settings shows the area without a page reload.
const fetchPocs = vi.fn();
vi.mock("@/lib/pocsApi", () => ({ fetchPocs: (signal: AbortSignal) => fetchPocs(signal) }));
vi.mock("@/hooks/useAccessToken", () => ({ useAccessToken: () => "token" }));

describe("usePocsFeature", () => {
  beforeEach(() => {
    fetchPocs.mockReset();
  });

  it("usePocsFeature_PocsSettingsSaved_ReadsAgain", async () => {
    fetchPocs.mockResolvedValueOnce({ status: "off" });
    const { result } = renderHook(() => usePocsFeature());
    await waitFor(() => expect(result.current.status).toBe("off"));

    fetchPocs.mockResolvedValueOnce({ status: "on", list: { pocs: [], mayImport: true, targets: [] } });
    act(() => announceSettingSaved("pocs"));

    await waitFor(() => expect(result.current.status).toBe("on"));
    expect(fetchPocs).toHaveBeenCalledTimes(2);
  });
});

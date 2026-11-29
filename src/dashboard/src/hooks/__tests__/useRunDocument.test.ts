import { renderHook, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

// 2026-11-29-c7c2a: the four markdown hooks read GET /api/runs/{runId}/documents/{name}; a 404 is no document.

vi.mock("@/lib/auth/session", () => ({ currentAccessToken: async () => null }));

import { useResultMarkdown } from "@/hooks/useResultMarkdown";
import { usePlanMarkdown } from "@/hooks/usePlanMarkdown";
import { useSpecMarkdown } from "@/hooks/useSpecMarkdown";
import { useAnalyzeMarkdown } from "@/hooks/useAnalyzeMarkdown";

function answer(status: number, body: string): Response {
  return {
    ok: status >= 200 && status < 300, status, text: async () => body, json: async () => JSON.parse(body),
    headers: { get: () => "text/markdown" },
  } as unknown as Response;
}

afterEach(() => vi.unstubAllGlobals());

describe("run document hooks", () => {
  it("useResultMarkdown reads the documents route", async () => {
    const fetchMock = vi.fn().mockResolvedValue(answer(200, "# Run Result"));
    vi.stubGlobal("fetch", fetchMock);

    const { result } = renderHook(() => useResultMarkdown("2026-11-29T10-00-00-a001"));

    await waitFor(() => expect(result.current.content).toBe("# Run Result"));
    expect(String(fetchMock.mock.calls[0][0])).toContain("/api/runs/2026-11-29T10-00-00-a001/documents/result");
    expect(result.current.error).toBeNull();
  });

  it("each markdown hook reads its own document name", async () => {
    const fetchMock = vi.fn().mockResolvedValue(answer(200, "body"));
    vi.stubGlobal("fetch", fetchMock);

    renderHook(() => usePlanMarkdown("r1"));
    renderHook(() => useSpecMarkdown("r1"));
    renderHook(() => useAnalyzeMarkdown("r1"));

    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(3));
    const urls = fetchMock.mock.calls.map((call) => String(call[0]));
    expect(urls.some((u) => u.endsWith("/api/runs/r1/documents/plan"))).toBe(true);
    expect(urls.some((u) => u.endsWith("/api/runs/r1/documents/spec"))).toBe(true);
    expect(urls.some((u) => u.endsWith("/api/runs/r1/documents/analysis"))).toBe(true);
  });

  it("a 404 is no document, not an error", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(answer(404, "")));

    const { result } = renderHook(() => useResultMarkdown("r1"));

    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.content).toBeNull();
    expect(result.current.error).toBeNull();
  });

  it("a server fault is an error", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(answer(500, "")));

    const { result } = renderHook(() => usePlanMarkdown("r1"));

    await waitFor(() => expect(result.current.error).not.toBeNull());
    expect(result.current.content).toBeNull();
  });

  it("no run reads nothing", () => {
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);

    const { result } = renderHook(() => useResultMarkdown(null));

    expect(result.current.content).toBeNull();
    expect(fetchMock).not.toHaveBeenCalled();
  });
});

import { apiFetch, refused } from "@/lib/apiResponse";

// 2026-11-29-c7c2a: a run's rendered documents over GET /api/runs/{runId}/documents/{name} — the route the
// MCP servers read as well. A 404 is "this run has no such document" (an unknown run, a cold cache, a preset
// that wrote none), so it answers null and the panel shows its empty state; any other failure throws.

export type RunDocumentName = "result" | "plan" | "spec" | "analysis";

export async function fetchRunDocument(runId: string, name: RunDocumentName): Promise<string | null> {
  const path = `/api/runs/${encodeURIComponent(runId)}/documents/${name}`;
  const res = await apiFetch(path);
  if (res.status === 404) return null;
  if (!res.ok) throw await refused(res, path);
  return res.text();
}

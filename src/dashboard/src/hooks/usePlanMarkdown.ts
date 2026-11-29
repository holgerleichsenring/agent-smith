"use client";

import { useRunDocument, type UseRunDocumentResult } from "./useRunDocument";

// p0235: pulls the run's plan.md from GET /api/runs/{runId}/documents/plan. For coding
// presets this is the agent's own plan (read back from the sandbox at
// run-finish). Returns null when the cache is cold (>24h), the run is unknown,
// or no plan was written — the dashboard then hides the plan panel.

export type UsePlanMarkdownResult = UseRunDocumentResult;

export function usePlanMarkdown(runId: string | null): UsePlanMarkdownResult {
  return useRunDocument(runId, "plan");
}

"use client";

import { useRunDocument, type UseRunDocumentResult } from "./useRunDocument";

// p0169j-c: pulls the rendered result.md from GET /api/runs/{runId}/documents/result.
// Returns null when the cache is cold (>24h), the run is unknown, or
// WriteRunResult hasn't fired yet for an in-flight run. Dashboard
// renders a PR-link fallback in that case.

export type UseResultMarkdownResult = UseRunDocumentResult;

export function useResultMarkdown(runId: string | null): UseResultMarkdownResult {
  return useRunDocument(runId, "result");
}

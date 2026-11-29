"use client";

import { useRunDocument, type UseRunDocumentResult } from "./useRunDocument";

// p0243: pulls the run's analyze.md from GET /api/runs/{runId}/documents/analysis — the
// analyzer's ProjectMap rendered as markdown (language, build/test commands,
// modules, test projects). Returns null when the cache is cold (>24h), the run
// is unknown, or no analysis was cached — the dashboard then hides the panel.

export type UseAnalyzeMarkdownResult = UseRunDocumentResult;

export function useAnalyzeMarkdown(runId: string | null): UseAnalyzeMarkdownResult {
  return useRunDocument(runId, "analysis");
}

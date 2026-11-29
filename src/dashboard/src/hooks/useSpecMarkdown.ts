"use client";

import { useRunDocument, type UseRunDocumentResult } from "./useRunDocument";

// p0390: pulls the run's work spec from GET /api/runs/{runId}/documents/spec — the current
// revision plus the revision list, each naming its cause. Returns null when the
// run derived no spec (a preset without DeriveSpecification, a ticketless run,
// or a cold cache); the Plan beat then shows only the plan.

export type UseSpecMarkdownResult = UseRunDocumentResult;

export function useSpecMarkdown(runId: string | null): UseSpecMarkdownResult {
  return useRunDocument(runId, "spec");
}

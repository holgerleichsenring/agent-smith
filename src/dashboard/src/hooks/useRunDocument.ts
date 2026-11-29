"use client";

import { useEffect, useState } from "react";
import { fetchRunDocument, type RunDocumentName } from "@/lib/runDocumentsApi";

// 2026-11-29-c7c2a: one named run document read over the documents route. Null content is a run without
// that document; the four markdown hooks name which one they read.

export interface UseRunDocumentResult {
  content: string | null;
  loading: boolean;
  error: string | null;
}

export function useRunDocument(runId: string | null, name: RunDocumentName): UseRunDocumentResult {
  const [content, setContent] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!runId) {
      setContent(null);
      setError(null);
      return;
    }
    let cancelled = false;
    setLoading(true);
    setError(null);
    fetchRunDocument(runId, name)
      .then((result) => {
        if (!cancelled) {
          setContent(result);
          setLoading(false);
        }
      })
      .catch((err: unknown) => {
        if (!cancelled) {
          setError(err instanceof Error ? err.message : String(err));
          setLoading(false);
        }
      });
    return () => { cancelled = true; };
  }, [runId, name]);

  return { content, loading, error };
}

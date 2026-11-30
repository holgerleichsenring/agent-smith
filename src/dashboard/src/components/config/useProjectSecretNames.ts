"use client";

import { useEffect, useState } from "react";
import { getProjectSecrets } from "@/lib/configApi";

// 2026-11-30-9f35c: the names a saved project stores, for the machine tab's auth picker — so a key only this project
// holds can be named. Empty for a new project, while it loads, and when the caller may not read them.
export function useProjectSecretNames(project: string, enabled: boolean): string[] {
  const [names, setNames] = useState<string[]>([]);
  useEffect(() => {
    if (!enabled || project === "") return;
    const abort = new AbortController();
    getProjectSecrets(project, abort.signal)
      .then((view) => { if (!abort.signal.aborted) setNames(view.secrets.map((s) => s.name)); })
      .catch(() => { if (!abort.signal.aborted) setNames([]); });
    return () => abort.abort();
  }, [project, enabled]);
  return enabled ? names : [];
}

/** The catalog's secrets and the project's stored names, each once (names compare case-insensitively). */
export function withProjectSecrets(catalog: { id: string }[], projectNames: string[]): { id: string }[] {
  const seen = new Set(catalog.map((s) => s.id.toUpperCase()));
  return [...catalog, ...projectNames.filter((n) => !seen.has(n.toUpperCase())).map((id) => ({ id }))];
}

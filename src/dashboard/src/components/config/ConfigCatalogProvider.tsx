"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";
import { fetchChanges } from "@/lib/configApi";
import { useShellScope } from "@/hooks/useShellScope";
import { useConfigCatalog, type UseConfigCatalog } from "./useConfigCatalog";

// p0353: ONE shared catalog instance for the whole config surface. The left rail
// (AppRail's ConfigRailSections) and the studio content pane used to call
// useConfigCatalog() independently, so an import/save/revert only refreshed the
// pane that ran `reload()` — the rail's count badges stayed stale until a
// remount. This provider lifts the single instance (plus the History "Changes"
// count) above both subtrees in the shell layout, so one `reload()` refreshes
// BOTH panes at once. Mirrors useCapabilities' single-source-of-truth intent,
// but as reactive context because reload() must re-render every consumer.
// 2026-12-01-7cfbb: read (on mount and on tab focus) only for a caller the whole shell is for.

interface ConfigCatalogContextValue extends UseConfigCatalog {
  /** Number of audit-log entries — the rail's History "Changes" badge. Null while
   *  loading or on failure (the badge renders no count then, never a fake 0). */
  changesCount: number | null;
}

const ConfigCatalogContext = createContext<ConfigCatalogContextValue | null>(null);

export function ConfigCatalogProvider({ children }: { children: React.ReactNode }) {
  const enabled = useShellScope() === "full";
  const { catalog, inheritedSandbox, loading, error, reload: reloadCatalog, refresh } = useConfigCatalog(enabled);
  const [changesCount, setChangesCount] = useState<number | null>(null);

  const loadChanges = useCallback(
    (signal?: AbortSignal) =>
      fetchChanges(signal)
        .then((changes) => setChangesCount(changes.length))
        .catch(() => {
          /* honest: no count rather than a fabricated 0 */
        }),
    [],
  );

  useEffect(() => {
    if (!enabled) return;
    const controller = new AbortController();
    void loadChanges(controller.signal);
    return () => controller.abort();
  }, [loadChanges, enabled]);

  // 2026-10-29-6bd3b: a tracker created in another tab was never offered by a project form left
  // open here — the catalog was read on mount and after this tab's own saves. Coming back into
  // view re-reads it quietly.
  useEffect(() => {
    if (!enabled) return;
    const onVisible = () => {
      if (document.visibilityState !== "visible") return;
      void Promise.all([refresh(), loadChanges()]);
    };
    document.addEventListener("visibilitychange", onVisible);
    return () => document.removeEventListener("visibilitychange", onVisible);
  }, [refresh, loadChanges, enabled]);

  // One reload() refreshes the catalog AND the changes count, so an import or a
  // revert updates the rail's per-kind badges and the History count together.
  const reload = useCallback(async () => {
    await Promise.all([reloadCatalog(), loadChanges()]);
  }, [reloadCatalog, loadChanges]);

  const value = useMemo<ConfigCatalogContextValue>(
    () => ({ catalog, inheritedSandbox, loading, error, reload, refresh, changesCount }),
    [catalog, inheritedSandbox, loading, error, reload, refresh, changesCount],
  );

  return <ConfigCatalogContext.Provider value={value}>{children}</ConfigCatalogContext.Provider>;
}

export function useConfigCatalogContext(): ConfigCatalogContextValue {
  const ctx = useContext(ConfigCatalogContext);
  if (!ctx) {
    throw new Error("useConfigCatalogContext must be used within a <ConfigCatalogProvider>");
  }
  return ctx;
}

/** 2026-12-02-cd21: the inherited-sandbox projection where a form only HINTS with it (a
 *  placeholder) — null outside the provider or when its fetch failed, so the form still renders. */
export function useInheritedSandbox(): UseConfigCatalog["inheritedSandbox"] {
  return useContext(ConfigCatalogContext)?.inheritedSandbox ?? null;
}

/** 2026-12-03-2ab4d: the catalog where a provider is mounted, else null — for a form that also renders outside the studio. */
export function useOptionalConfigCatalog(): ConfigCatalogContextValue["catalog"] | null {
  return useContext(ConfigCatalogContext)?.catalog ?? null;
}

"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import type {
  InheritedSandboxProjection,
  StudioAgent,
  StudioConnection,
  StudioDesignSource,
  StudioMcpServer,
  StudioProject,
  StudioRepo,
  StudioSecret,
  StudioTracker,
} from "@/lib/configApi";
import {
  fetchInheritedSandbox,
  agentsApi,
  trackersApi,
  connectionsApi,
  reposApi,
  projectsApi,
  mcpServersApi,
  designSourcesApi,
  secretsApi,
} from "@/lib/configApi";

// p0345: loads all seven catalogs at once. The whole catalog is needed even for
// a single list view because the FK pickers (agent/tracker/repos/secret) resolve
// against the OTHER catalogs — a project card can only render "agent → gpt-5"
// if the agents catalog is present. p0345b adds connections: conn-scoped repo
// refs ("conn/Name") resolve against it.

export interface ConfigCatalog {
  agents: StudioAgent[];
  trackers: StudioTracker[];
  connections: StudioConnection[];
  repos: StudioRepo[];
  projects: StudioProject[];
  "mcp-servers": StudioMcpServer[];
  "design-sources": StudioDesignSource[];
  secrets: StudioSecret[];
}

const EMPTY: ConfigCatalog = {
  agents: [],
  trackers: [],
  connections: [],
  repos: [],
  projects: [],
  "mcp-servers": [],
  "design-sources": [],
  secrets: [],
};

export interface UseConfigCatalog {
  catalog: ConfigCatalog;
  /** 2026-09-22-6968: what each project would inherit if it declared no sandbox block —
   *  the placeholder every null-means-inherit control on the project form shows. Null
   *  when the projection could not be read: the tab then says so rather than drawing
   *  blanks that would read as "inherits nothing". */
  inheritedSandbox: InheritedSandboxProjection | null;
  loading: boolean;
  /** The thrown value, not its message — the studio renders a refusal as a state. */
  error: Error | null;
  reload: () => Promise<void>;
  /** 2026-10-29-6bd3b: the same read without the loading state, so the cards and an open
   *  form are not swapped for "Loading…" when the tab comes back into view. */
  refresh: () => Promise<void>;
}

/**
 * By id, case-insensitively. Only the top-level catalogs: a project's own `repos` and
 * `templates` stay in declaration order, which 2026-09-15-a2d0 pinned as load-bearing.
 */
function byId<T extends { id: string }>(rows: T[]): T[] {
  return [...rows].sort((a, b) =>
    a.id.localeCompare(b.id, undefined, { sensitivity: "base" }));
}

/** 2026-12-01-7cfbb: enabled false reads nothing until it turns true. */
export function useConfigCatalog(enabled = true): UseConfigCatalog {
  const [catalog, setCatalog] = useState<ConfigCatalog>(EMPTY);
  const [inheritedSandbox, setInheritedSandbox] = useState<InheritedSandboxProjection | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<Error | null>(null);

  // 2026-10-29-6bd3b: a quiet re-read can still be in flight when a save's reload starts; only the
  // latest read may land, or the older answer would overwrite the newer one.
  const latest = useRef(0);
  const load = useCallback(async (signal?: AbortSignal, quiet = false) => {
    const read = ++latest.current;
    if (!quiet) setLoading(true);
    setError(null);
    try {
      const [agents, trackers, connections, repos, projects, mcp, designSources, secrets, inherited] =
        await Promise.all([
          agentsApi.list(signal),
          trackersApi.list(signal),
          connectionsApi.list(signal),
          reposApi.list(signal),
          projectsApi.list(signal),
          mcpServersApi.list(signal),
          designSourcesApi.list(signal),
          secretsApi.list(signal),
          // Advisory, never load-bearing: the catalog is what the studio EDITS and the
          // inherited values only label its controls, so a refusal here must not take
          // the whole studio down with it.
          fetchInheritedSandbox(signal).catch(() => null),
        ]);
      if (read !== latest.current) return;
      setInheritedSandbox(inherited);
      // 2026-09-15-9b3e: sorted HERE, not at the render sites. The store returns a SELECT
      // with no ORDER BY, and ten places render one of these arrays — the cards, the agent,
      // tracker, repos and three secret pickers, the key-secret picker, the connection
      // dropdown, the repo inventory and the template editor's project list. Sorting once
      // where they are loaded reaches every one; sorting where they are drawn reaches one.
      setCatalog({
        agents: byId(agents),
        trackers: byId(trackers),
        connections: byId(connections),
        repos: byId(repos),
        projects: byId(projects),
        "mcp-servers": byId(mcp),
        "design-sources": byId(designSources),
        secrets: byId(secrets),
      });
    } catch (err) {
      if ((err as Error).name === "AbortError" || read !== latest.current) return;
      setError(err as Error);
    } finally {
      if (read === latest.current) setLoading(false);
    }
  }, []);

  useEffect(() => {
    if (!enabled) return;
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load, enabled]);

  const reload = useCallback(() => load(), [load]);
  const refresh = useCallback(() => load(undefined, true), [load]);

  return { catalog, inheritedSandbox, loading, error, reload, refresh };
}

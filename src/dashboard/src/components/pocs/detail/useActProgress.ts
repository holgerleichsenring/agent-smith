"use client";

import { useCallback, useEffect, useState } from "react";
import type { PocActRun, PocClusterAct, PocDetail, PocRevisionRow } from "@/lib/pocsApi";

// 2026-12-02-8d8d: which act the cluster card follows. A click shows its act running at once (pending) and keeps it until
// a page read lists the run the POST named, so the buttons never come back between the answer and that read; a refused
// POST drops it. A run seen running on this page, or started from it, is watched: its end stays open for a moment.
// Gating reads the pending act, the newest act run while it runs, or any other live run of the PoC — never busy alone.
// 2026-12-02-765fa: an answer to a read started after the run id arrived that neither lists the run nor names it live
// drops the pending act (the server lists it from the moment it answers the POST); a read started before never does.
// The page reads again while `following`.
// 2026-12-02-29a3c: and which revision is on its way — the one whose own run the server names live — so the frame shows it
// under the header in the same card; the act's card, busyAct and otherRun keep their meaning.

export type ActCard =
  | { kind: "pending"; act: PocClusterAct; startedAt: string }
  | { kind: "run"; run: PocActRun; watched: boolean; last: boolean };

export interface ActProgress {
  card: ActCard | null;
  /** The act under way (pending or running), or null. */
  busyAct: PocClusterAct | null;
  /** Another run of the PoC is live (a revision's deploy, say). */
  otherRun: boolean;
  /** A later read has a run to show: the server names one live, or a pending act holds its run id. */
  following: boolean;
  begin: (act: PocClusterAct) => void;
  queued: (runId: string) => void;
  drop: () => void;
  /** 2026-12-02-29a3c: the revision whose run is the PoC's live run, or null. */
  revision: PocRevisionRow | null;
}

interface Pending {
  act: PocClusterAct;
  at: string;
  runId: string | null;
  /** The newest read started when the run id arrived; only a read started after it may drop the pending act. */
  since: number;
}

function names(poc: PocDetail, runId: string): boolean {
  return poc.liveRunId === runId || (poc.actRuns ?? []).some((run) => run.runId === runId);
}

/** `request` numbers the read `poc` came from (reads are numbered when they start); `issued` names the newest started. */
export function useActProgress(poc: PocDetail, request: number, issued: () => number, revisions: PocRevisionRow[] = []): ActProgress {
  const [pending, setPending] = useState<Pending | null>(null);
  const [watched, setWatched] = useState<ReadonlySet<string>>(() => new Set());
  const runs = poc.actRuns ?? [];
  const latest = runs[0] ?? null;
  const listed = !!pending?.runId && runs.some((run) => run.runId === pending.runId);
  const orphaned = !!pending?.runId && request > pending.since && !names(poc, pending.runId);
  const watch = useCallback((runId: string) => setWatched((was) => (was.has(runId) ? was : new Set(was).add(runId))), []);

  useEffect(() => {
    if (listed || orphaned) setPending(null);
  }, [listed, orphaned]);
  useEffect(() => {
    if (latest?.outcome === "running") watch(latest.runId);
  }, [latest?.outcome, latest?.runId, watch]);

  const begin = useCallback((act: PocClusterAct) => setPending({ act, at: new Date().toISOString(), runId: null, since: 0 }), []);
  const queued = useCallback((runId: string) => {
    watch(runId);
    const since = issued();
    setPending((was) => (was ? { ...was, runId, since } : was));
  }, [watch, issued]);
  const drop = useCallback(() => setPending(null), []);

  const open = pending && !listed && !orphaned ? pending : null;
  const card: ActCard | null = open ? { kind: "pending", act: open.act, startedAt: open.at }
    : latest ? { kind: "run", run: latest, watched: watched.has(latest.runId), last: latest.runId === poc.lastRunId }
    : null;
  const busyAct = open ? open.act : latest?.outcome === "running" ? latest.act : null;
  const following = !!poc.liveRunId || !!open?.runId;
  const revision = poc.liveRunId ? revisions.find((row) => row.runId === poc.liveRunId) ?? null : null;
  return { card, busyAct, otherRun: !busyAct && !!poc.liveRunId, following, begin, queued, drop, revision };
}

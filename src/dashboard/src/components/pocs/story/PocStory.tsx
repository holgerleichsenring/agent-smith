"use client";

import { useEffect, useRef, useState } from "react";
import { useT } from "@/hooks/useT";
import type { PocDetail, PocRevisionRow } from "@/lib/pocsApi";
import { fetchRunSteps, type RunStepRow } from "@/lib/runStepsApi";
import type { RunAct } from "../detail/actRefusal";
import { RevisionStory } from "./RevisionStory";

// 2026-12-01-7cfbc: a PoC's story on its detail page — every revision newest first, the newest and the one that runs
// open. An open revision's steps are read once; the newest one's again on every re-read of the page while the PoC's run
// is under way, so its stages advance without a reload. A failed steps read leaves the revision to decide its stages.

export function PocStory({ poc, revisions, mayRollBack, busy, onAct, onRetry }: {
  poc: PocDetail; revisions: PocRevisionRow[]; mayRollBack: boolean; busy: boolean; onAct: RunAct;
  /** 2026-12-01-7adeb: Retry for the revision the server names in retryRevision. */
  onRetry?: (revision: number) => void;
}) {
  const t = useT();
  const newest = revisions[0]?.number;
  const [open, setOpen] = useState<Set<number>>(
    () => new Set(revisions.filter((row) => row.number === newest || row.current).map((row) => row.number)));
  const steps = useOpenRevisionSteps(poc.id, revisions, open, poc.liveRunId ?? null);
  const toggle = (n: number) => setOpen((was) => {
    const next = new Set(was);
    if (!next.delete(n)) next.add(n);
    return next;
  });
  return (
    <section className="poc-box poc-story" data-testid="poc-detail-revisions" aria-label={t("pocs.story.title")}>
      <h2>{t("pocs.story.titleOf", { title: poc.title })}</h2>
      {poc.liveRunId && <p className="poc-meta" data-testid="poc-story-live">{t("pocs.story.live")}</p>}
      {revisions.length === 0 ? <p className="poc-meta">{t("pocs.story.none")}</p> : revisions.map((row) => (
        <RevisionStory key={row.number} pocId={poc.id} row={row} steps={row.runId ? steps[row.runId] ?? null : null}
          url={poc.url} live={!!poc.liveRunId && row.number === newest} open={open.has(row.number)}
          onToggle={() => toggle(row.number)} mayRollBack={mayRollBack} busy={busy} onAct={onAct}
          onRetry={onRetry && poc.retryRevision === row.number ? () => onRetry(row.number) : undefined} />
      ))}
    </section>
  );
}

// 2026-12-01-e317: the read that finds the run ended reads the steps once more — the newest revision's and the ended
// run's — so the story settles on the outcome the header and the failure banner already show from that same read.
// Before, the steps stayed those of the last read while the run was under way (Build still running) until a reload.
// 2026-12-01-9351b: the steps are read through the PoC, so a co-maker reads them too.
function useOpenRevisionSteps(pocId: number, revisions: PocRevisionRow[], open: Set<number>, liveRunId: string | null) {
  const [steps, setSteps] = useState<Record<string, RunStepRow[] | null>>({});
  const asked = useRef(new Set<string>());
  const lastLive = useRef<string | null>(null);
  useEffect(() => {
    const abort = new AbortController();
    const ended = lastLive.current !== null && lastLive.current !== liveRunId ? lastLive.current : null;
    lastLive.current = liveRunId;
    if (ended) asked.current.delete(ended);
    revisions.forEach((row, i) => {
      if (!row.runId || !open.has(row.number)) return;
      const again = i === 0 && (liveRunId !== null || ended !== null);
      if (asked.current.has(row.runId) && !again) return;
      asked.current.add(row.runId);
      const runId = row.runId;
      fetchRunSteps(runId, abort.signal, pocId)
        .then((read) => setSteps((was) => ({ ...was, [runId]: read })))
        .catch(() => {
          // An aborted read is asked again by the next pass; a failed one leaves the revision to decide its stages.
          if (abort.signal.aborted) asked.current.delete(runId);
          else setSteps((was) => ({ ...was, [runId]: was[runId] ?? null }));
        });
    });
    return () => abort.abort();
  }, [pocId, revisions, open, liveRunId]);
  return steps;
}

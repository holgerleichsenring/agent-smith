"use client";

import { useEffect, useRef, useState } from "react";
import { useDateLocale, useT } from "@/hooks/useT";
import type { PocDetail, PocRevisionRow } from "@/lib/pocsApi";
import { fetchRunSteps, type RunStepRow } from "@/lib/runStepsApi";
import type { RunAct } from "../detail/actRefusal";
import { ActStoryRow } from "./ActStoryRow";
import { RevisionStory } from "./RevisionStory";
import { foldStory, foldSummary, type StoryEntry } from "./storyFold";

// 2026-12-01-7cfbc: a PoC's story on its detail page — every revision newest first, the newest and the one that runs
// open. An open revision's steps are read once; the newest one's again on every re-read of the page while the PoC's run
// is under way, so its stages advance without a reload. A failed steps read leaves the revision to decide its stages.
// 2026-12-02-8d8d: the PoC's act runs join the feed (ActStoryRow), and older entries fold into one line (storyFold) with
// Show all; a revision is live only while its own run is the PoC's live run, so an act run no longer marks the newest.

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
  const [all, setAll] = useState(false);
  const toggle = (n: number) => setOpen((was) => {
    const next = new Set(was);
    if (!next.delete(n)) next.add(n);
    return next;
  });
  const fold = foldStory(revisions, poc.actRuns ?? [], all);
  return (
    <section className="poc-box poc-story" data-testid="poc-detail-revisions" aria-label={t("pocs.story.title")}>
      <h2>{t("pocs.story.titleOf", { title: poc.title })}</h2>
      {poc.liveRunId && <p className="poc-meta" data-testid="poc-story-live">{t("pocs.story.live")}</p>}
      {revisions.length === 0 && <p className="poc-meta">{t("pocs.story.none")}</p>}
      {fold.shown.map((entry) => entry.kind === "act" ? <ActStoryRow key={entry.run.runId} pocId={poc.id} run={entry.run} /> : (
        <RevisionStory key={entry.row.number} pocId={poc.id} row={entry.row} steps={entry.row.runId ? steps[entry.row.runId] ?? null : null}
          url={poc.url} live={!!entry.row.runId && entry.row.runId === poc.liveRunId} open={open.has(entry.row.number)}
          onToggle={() => toggle(entry.row.number)} mayRollBack={mayRollBack} busy={busy} onAct={onAct}
          onRetry={onRetry && poc.retryRevision === entry.row.number ? () => onRetry(entry.row.number) : undefined} />
      ))}
      {fold.folded.length > 0 && <FoldLine folded={fold.folded} onShowAll={() => setAll(true)} />}
    </section>
  );
}

// 2026-12-02-8d8d: what the fold holds in one line — "46 older revisions · 3 went live · 5 older actions · last 30 Oct".
function FoldLine({ folded, onShowAll }: { folded: StoryEntry[]; onShowAll: () => void }) {
  const t = useT();
  const locale = useDateLocale();
  const sum = foldSummary(folded);
  const parts = [
    sum.revisions > 0 ? t("pocs.story.fold.revisions", { count: sum.revisions }) : null,
    sum.revisions > 0 ? t("pocs.story.fold.live", { count: sum.wentLive }) : null,
    sum.acts > 0 ? t("pocs.story.fold.acts", { count: sum.acts }) : null,
    sum.last ? t("pocs.story.fold.last", { at: new Date(sum.last).toLocaleDateString(locale, { day: "numeric", month: "short" }) }) : null,
  ].filter((part): part is string => part !== null);
  return (
    <div className="poc-story-fold" data-testid="poc-story-fold">
      <span className="poc-meta" data-testid="poc-story-fold-summary">{parts.join(" · ")}</span>
      <button type="button" className="btn" data-testid="poc-story-show-all" onClick={onShowAll}>{t("pocs.story.fold.showAll")}</button>
    </div>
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
    revisions.forEach((row) => {
      if (!row.runId || !open.has(row.number)) return;
      const again = row.runId === liveRunId || row.runId === ended; // 2026-12-02-8d8d: its own run, not any run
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

import type { PocActRun, PocRevisionRow } from "@/lib/pocsApi";

// 2026-12-02-8d8d: a PoC's story as one feed of revisions and act runs, newest first, folded so that fifty revisions do
// not make a page fifty rows long. Always shown: the current revision (none: the newest), the newest revision and an act
// that runs. Then the STORY_RECENT_SHOWN most recent other entries; everything older is folded and summed up in one line.

/** The other entries shown above the fold: enough to see what happened lately, few enough that the page stays short. */
export const STORY_RECENT_SHOWN = 3;

export type StoryEntry =
  | { kind: "revision"; at: string; row: PocRevisionRow }
  | { kind: "act"; at: string; run: PocActRun };

export interface StoryFold {
  shown: StoryEntry[];
  folded: StoryEntry[];
}

export interface FoldSummary {
  revisions: number;
  wentLive: number;
  acts: number;
  /** The newest folded entry's time. */
  last: string | null;
}

/** Milliseconds of an ISO time; an entry without one sorts as the oldest. */
function msOf(at: string): number {
  const ms = Date.parse(at);
  return Number.isNaN(ms) ? 0 : ms;
}

function newestFirst(a: StoryEntry, b: StoryEntry): number {
  if (msOf(a.at) !== msOf(b.at)) return msOf(b.at) - msOf(a.at);
  if (a.kind === "revision" && b.kind === "revision") return b.row.number - a.row.number;
  return a.kind === "act" ? -1 : 1;
}

function isPinned(entry: StoryEntry, anchor: number | undefined, newest: number | undefined): boolean {
  if (entry.kind === "act") return entry.run.outcome === "running";
  return entry.row.number === anchor || entry.row.number === newest;
}

/** The feed split into what shows and what folds; `all` shows everything. */
export function foldStory(revisions: PocRevisionRow[], acts: PocActRun[], all = false): StoryFold {
  const entries: StoryEntry[] = [
    ...revisions.map((row): StoryEntry => ({ kind: "revision", at: row.uploadedAt ?? "", row })),
    ...acts.map((run): StoryEntry => ({ kind: "act", at: run.startedAt, run })),
  ].sort(newestFirst);
  if (all) return { shown: entries, folded: [] };
  const newest = revisions.reduce<number | undefined>((max, row) => (max === undefined || row.number > max ? row.number : max), undefined);
  const anchor = revisions.find((row) => row.current)?.number ?? newest;
  const others = entries.filter((entry) => !isPinned(entry, anchor, newest));
  const recent = new Set(others.slice(0, STORY_RECENT_SHOWN));
  return {
    shown: entries.filter((entry) => isPinned(entry, anchor, newest) || recent.has(entry)),
    folded: others.slice(STORY_RECENT_SHOWN),
  };
}

/** A revision went live: its rollout settled healthy, or its address answered without Argo CD (2026-12-02-d5ff). */
export function wentLive(row: PocRevisionRow): boolean {
  return row.rolloutState === "healthy" || !!row.liveUrl;
}

export function foldSummary(folded: StoryEntry[]): FoldSummary {
  const revisions = folded.flatMap((entry) => (entry.kind === "revision" ? [entry.row] : []));
  return {
    revisions: revisions.length,
    wentLive: revisions.filter(wentLive).length,
    acts: folded.length - revisions.length,
    last: folded.find((entry) => entry.at)?.at ?? null,
  };
}

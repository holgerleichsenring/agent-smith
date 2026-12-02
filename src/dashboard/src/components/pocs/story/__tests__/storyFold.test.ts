import { describe, expect, it } from "vitest";
import type { PocActRun, PocRevisionRow } from "@/lib/pocsApi";
import { foldStory, foldSummary, STORY_RECENT_SHOWN, type StoryEntry } from "../storyFold";

// 2026-12-02-8d8d: the story's fold — the current revision (none: the newest), the newest revision and a running act are
// never folded; then the STORY_RECENT_SHOWN most recent other entries; the rest folds and is summed up.

const day = (n: number) => new Date(Date.UTC(2026, 9, n, 10)).toISOString();

function revision(number: number, over: Partial<PocRevisionRow> = {}): PocRevisionRow {
  return {
    number, state: "built", digest: null, rolloutState: "failed", rolloutAt: null, runId: `r-${number}`, commitSha: null,
    mayRollBack: false, current: false, uploadedAt: day(number), ...over,
  };
}

function act(runId: string, at: string, outcome: PocActRun["outcome"] = "done"): PocActRun {
  return { runId, act: "apply", actor: "ann", byYou: false, startedAt: at, finishedAt: null, outcome, reason: null, expiry: false };
}

const numbers = (entries: StoryEntry[]) => entries.map((e) => (e.kind === "revision" ? `r${e.row.number}` : e.run.runId));

function fifty(current: number): PocRevisionRow[] {
  return Array.from({ length: 50 }, (_, i) => 50 - i).map((n) => revision(n, {
    current: n === current, rolloutState: n % 10 === 0 || n === current ? "healthy" : "failed", uploadedAt: new Date(Date.UTC(2026, 8, 1) + n * 3_600_000).toISOString(),
  }));
}

describe("foldStory", () => {
  it("FiftyRevisions_ShowsTheCurrentTheNewestAndThreeMore_FoldsTheRest", () => {
    const { shown, folded } = foldStory(fifty(48), []);
    expect(numbers(shown)).toEqual(["r50", "r49", "r48", "r47", "r46"]);
    expect(folded).toHaveLength(45);
    expect(STORY_RECENT_SHOWN).toBe(3);
  });

  it("CurrentIsTheNewest_ShowsItAndThreeMore", () => {
    expect(numbers(foldStory(fifty(50), []).shown)).toEqual(["r50", "r49", "r48", "r47"]);
  });

  it("NoCurrentRevision_PinsTheNewest", () => {
    const { shown } = foldStory([revision(5), revision(4), revision(3), revision(2), revision(1)], []);
    expect(numbers(shown)).toEqual(["r5", "r4", "r3", "r2"]);
  });

  it("FailedRevisionsNewerThanCurrent_OnlyTheNewestIsPinned", () => {
    const rows = [6, 5, 4, 3, 2, 1].map((n) => revision(n, { current: n === 1, rolloutState: n === 1 ? "healthy" : "failed" }));
    const { shown, folded } = foldStory(rows, []);
    expect(numbers(shown)).toEqual(["r6", "r5", "r4", "r3", "r1"]);
    expect(numbers(folded)).toEqual(["r2"]);
  });

  it("ARunningAct_IsNeverFolded_ActsInterleaveByTime", () => {
    const rows = [revision(9, { current: true }), revision(8), revision(7), revision(6), revision(5)];
    const acts = [act("a-new", day(12)), act("a-mid", day(9)), act("a-old", day(1), "running")];
    const { shown, folded } = foldStory(rows, acts);
    expect(numbers(shown)).toEqual(["a-new", "a-mid", "r9", "r8", "a-old"]);
    expect(numbers(folded)).toEqual(["r7", "r6", "r5"]);
  });

  it("OnlyActs_FoldTheOlderActs", () => {
    const acts = [1, 2, 3, 4, 5].map((n) => act(`a-${n}`, day(n)));
    const { shown, folded } = foldStory([], acts);
    expect(numbers(shown)).toEqual(["a-5", "a-4", "a-3"]);
    expect(foldSummary(folded)).toEqual({ revisions: 0, wentLive: 0, acts: 2, last: day(2) });
  });

  it("ShowAll_ShowsEverything", () => {
    expect(foldStory(fifty(48), [], true)).toEqual({ shown: expect.any(Array), folded: [] });
    expect(foldStory(fifty(48), [], true).shown).toHaveLength(50);
  });
});

describe("foldSummary", () => {
  it("CountsRevisions_TheOnesThatWentLive_AndTheActs", () => {
    const { folded } = foldStory(fifty(48), [act("a-1", new Date(Date.UTC(2026, 8, 1)).toISOString())]);
    const sum = foldSummary(folded);
    expect(sum).toMatchObject({ revisions: 45, wentLive: 4, acts: 1 });
    expect(sum.last).toBe(new Date(Date.UTC(2026, 8, 1) + 45 * 3_600_000).toISOString());
  });

  it("AnAddressThatAnswered_WentLive", () => {
    const rows = [revision(5, { current: true }), revision(4), revision(3), revision(2), revision(1, { rolloutState: "unfollowed", liveUrl: "https://x" })];
    expect(foldSummary(foldStory(rows, []).folded).wentLive).toBe(1);
  });
});

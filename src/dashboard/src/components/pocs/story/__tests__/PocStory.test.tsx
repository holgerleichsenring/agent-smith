import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PocActRun, PocDetail, PocRevisionRow } from "@/lib/pocsApi";
import { PocStory } from "../PocStory";

// 2026-12-02-8d8d: the story holds the PoC's act runs beside its revisions and folds older entries into one line with
// Show all, which brings an older revision's Roll back back into reach; a revision is live only while its own run is.

const fetchSteps = vi.fn();
vi.mock("@/lib/runStepsApi", () => ({ fetchRunSteps: (...args: unknown[]) => fetchSteps(...args) }));

const onAct = vi.fn();

function poc(over: Partial<PocDetail> = {}): PocDetail {
  return {
    id: 4, name: "todo", title: "todo", address: "todo", project: "poc-ann", target: "main", host: null, url: null, state: "ready",
    ownerName: "Ann", lastRunId: null, desired: { replicas: 1, revision: 48, imageDigest: null, readinessPath: null },
    deletePending: false, mayAct: true, acts: { stop: true, start: false, rollback: true, apply: true, delete: true, remove: true },
    readinessPathMaxChars: 200, audit: [], ...over,
  };
}

const BASE = Date.UTC(2026, 9, 1);

function revisions(current: number): PocRevisionRow[] {
  return Array.from({ length: 50 }, (_, i) => 50 - i).map((n) => ({
    number: n, state: "built", digest: null, rolloutState: n === current || n % 10 === 0 ? "healthy" : "failed", rolloutAt: null,
    runId: `r-${n}`, commitSha: null, mayRollBack: n === 10, current: n === current, uploadedAt: new Date(BASE + n * 3_600_000).toISOString(),
  }));
}

function act(over: Partial<PocActRun> = {}): PocActRun {
  return {
    runId: "a-1", act: "apply", actor: "ann-person", byYou: true, startedAt: new Date(BASE + 60 * 3_600_000).toISOString(),
    finishedAt: new Date(BASE + 60 * 3_600_000 + 48_000).toISOString(), outcome: "done", reason: null, expiry: false, ...over,
  };
}

beforeEach(() => {
  fetchSteps.mockReset();
  fetchSteps.mockResolvedValue([]);
});

function story(detail: PocDetail, rows: PocRevisionRow[]) {
  render(<PocStory poc={detail} revisions={rows} mayRollBack busy={false} onAct={onAct} />);
}

describe("PocStory", () => {
  it("PocStory_ActRun_IsARowWithOutcomeWhoAndDuration", () => {
    story(poc({ actRuns: [act()] }), revisions(48).slice(0, 3));
    const row = screen.getByTestId("poc-story-act-a-1");
    expect(row).toHaveTextContent("Apply");
    expect(screen.getByTestId("poc-story-act-a-1-outcome")).toHaveTextContent("Applied");
    expect(row).toHaveTextContent("by you");
    expect(screen.getByTestId("poc-story-act-a-1-took")).toHaveTextContent("48 s");
    expect(screen.getByTestId("poc-story-act-a-1-run")).toHaveAttribute("href", "/pocs/4/rollouts/a-1");
  });

  it("PocStory_FiftyRevisions_FoldsTheOlderOnesIntoOneLine", () => {
    story(poc({ actRuns: [act({ startedAt: new Date(BASE).toISOString() })] }), revisions(48));
    for (const n of [50, 49, 48, 47, 46]) expect(screen.getByTestId(`poc-detail-revision-${n}`)).toBeInTheDocument();
    expect(screen.queryByTestId("poc-detail-revision-45")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-story-act-a-1")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-story-fold-summary")).toHaveTextContent("45 older revisions · 4 went live · 1 older action · last");
  });

  it("PocStory_ShowAll_ShowsEveryRevision_SoAnOlderRollBackIsReachable", () => {
    story(poc(), revisions(48));
    expect(screen.queryByTestId("poc-detail-revision-10-rollback")).not.toBeInTheDocument();
    fireEvent.click(screen.getByTestId("poc-story-show-all"));
    expect(screen.queryByTestId("poc-story-fold")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-revision-1")).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("poc-detail-revision-10-rollback"));
    expect(onAct).toHaveBeenCalledWith("rollback", { revision: 10 });
  });

  it("PocStory_ARunningActIsNeverFolded", () => {
    story(poc({ liveRunId: "a-2", actRuns: [act({ runId: "a-2", outcome: "running", finishedAt: null, startedAt: new Date(BASE).toISOString() })] }),
      revisions(48));
    expect(screen.getByTestId("poc-story-act-a-2-outcome")).toHaveTextContent("Running");
  });

  it("PocStory_DuringAnActRun_TheNewestRevisionIsNotLive", () => {
    story(poc({ liveRunId: "a-2", actRuns: [act({ runId: "a-2", outcome: "running", finishedAt: null })] }), revisions(50).slice(0, 3));
    expect(screen.getByTestId("poc-detail-revision-50-gist")).not.toHaveClass("run");
  });

  it("PocStory_FewEntries_NoFoldLine", () => {
    story(poc(), revisions(50).slice(0, 4));
    expect(screen.queryByTestId("poc-story-fold")).not.toBeInTheDocument();
  });
});

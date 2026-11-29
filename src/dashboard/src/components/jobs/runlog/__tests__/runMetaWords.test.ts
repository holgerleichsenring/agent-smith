import { translator } from "@/lib/i18n/translate";
import { describe, expect, it } from "vitest";
import type { RunSnapshot } from "@/types/hub-events";
import { detailLines as detailLinesIn, elapsedWords as elapsedWordsIn, metaParts as metaPartsIn, spanWords, stateWords as stateWordsIn } from "../runMetaWords";

const en = translator("en");
type DropLead<P extends unknown[], N extends number> = N extends 1 ? (P extends [unknown, ...infer R] ? R : never)
  : P extends [unknown, unknown, ...infer R] ? R : never;
const detailLines = (...args: DropLead<Parameters<typeof detailLinesIn>, 2>) => detailLinesIn(en, "en-GB", ...args);
const elapsedWords = (...args: DropLead<Parameters<typeof elapsedWordsIn>, 1>) => elapsedWordsIn(en, ...args);
const metaParts = (...args: DropLead<Parameters<typeof metaPartsIn>, 1>) => metaPartsIn(en, ...args);
const stateWords = (...args: DropLead<Parameters<typeof stateWordsIn>, 1>) => stateWordsIn(en, ...args);

// 2026-11-17-6d9ea: the run page's one meta line and its details.

function snap(over: Partial<RunSnapshot> = {}): RunSnapshot {
  return {
    runId: "r1", pipeline: "fix-bug", trigger: "ticket", repos: [], status: "running", prUrl: null, summary: null,
    startedAt: "2026-10-13T06:00:00Z", finishedAt: null, sandboxes: 1, stepIndex: 4, stepName: null, totalSteps: 12,
    lastEventType: null, costUsd: 4.5, llmCalls: 12, ticketId: null, ticketTitle: null, agentName: "openai/gpt",
    cancelRequested: false, ...over,
  };
}

const NOW = Date.parse("2026-10-13T07:18:00Z");
const text = (s: RunSnapshot, steps = 36) => metaParts(s, steps, NOW).map((p) => p.text).join(" · ");

describe("runMetaWords", () => {
  it("metaParts_LiveRun_SaysStepOfTotalAndTimeSoFar", () => {
    expect(text(snap({ budgetCapUsd: 30, workShape: "mixed",
      liveCompute: { pods: [1, 2, 3].map((n) => ({ repo: `r${n}`, image: "i", mem: "1Gi", endReason: null, exitCode: null, oomKilled: null })), totalMem: "3Gi" } })))
      .toBe("running · step 4 of 12 · 1h 18m so far · $4.50 of $30.00 · 3 pods · 3Gi · shape mixed");
  });

  it("metaParts_ACancelledRun_SaysWhoCancelled", () => {
    expect(text(snap({ status: "cancelled", finishedAt: "2026-10-13T07:36:00Z", cancelledBy: "ada (token agent)" })))
      .toContain("cancelled by ada (token agent)");
  });

  it("metaParts_FinishedRun_SaysStepsReachedAndTheSpan", () => {
    expect(text(snap({ status: "success", finishedAt: "2026-10-13T07:36:00Z" }))).toBe("done · 36 steps · 1h 36m · $4.50");
  });

  it("metaParts_CostNearAndOverTheCap_CarriesTheTone", () => {
    expect(metaParts(snap({ budgetCapUsd: 5 }), 1, NOW).find((p) => p.key === "cost")?.tone).toBe("near");
    expect(metaParts(snap({ budgetCapUsd: 4 }), 1, NOW).find((p) => p.key === "cost")?.tone).toBe("over");
    expect(metaParts(snap({ budgetCapUsd: 50 }), 1, NOW).find((p) => p.key === "cost")?.tone).toBeUndefined();
  });

  it("stateWords_EveryState", () => {
    expect(stateWords(snap({ status: "queued", queuePosition: 2 }))).toEqual({ text: "queued, place 2", tone: "run" });
    expect(stateWords(snap({ status: "waiting_for_input" }))).toEqual({ text: "waits for your answer", tone: "person" });
    expect(stateWords(snap({ status: "waiting_for_input", queuePosition: 3 }))).toEqual({ text: "resuming, place 3", tone: "run" });
    expect(stateWords(snap({ status: "failed" }))).toEqual({ text: "failed", tone: "bad" });
    expect(stateWords(snap({ status: "cancelled" })).tone).toBe("quiet");
  });

  // 2026-11-22-7103a: a shortfall stopped before its contract — red, as the status line draws it.
  it("StateWords_Shortfall_IsBad", () => {
    expect(stateWords(snap({ status: "shortfall" }))).toEqual({ text: "done, with a shortfall", tone: "bad" });
  });

  it("RunPageHead_AnyState_StateWordIsTheStatusHeadInItsTone", () => {
    for (const line of [{ text: "Working on spec 1 of 2", tone: "run" as const }, { text: "1 of 2 specs delivered", tone: "bad" as const },
      { text: "Waits for your answer", tone: "person" as const }]) {
      expect(metaParts(snap(), 1, NOW, line)[0]).toEqual({ key: "state", ...line });
    }
  });

  it("spanWords_And_elapsedWords", () => {
    expect(spanWords(43)).toBe("43s");
    expect(spanWords(725)).toBe("12m 05s");
    expect(spanWords(0)).toBeNull();
    expect(elapsedWords(snap(), NOW)).toBe("1h 18m so far");
  });

  it("detailLines_SayEverythingTheMetaLineLeavesOut", () => {
    const lines = detailLines(snap({ budgetCapUsd: 5, budgetTier: "medium", reservedGiMinutes: 6.2, workShape: "mixed", workShapeReason: "two kinds of work",
      timeSplit: { modelMs: 360000, sandboxMs: 120000, scaffoldingMs: 60000, throttleMs: 0 } }), ["server", "client"], { commands: 7, lastCommand: "dotnet test" });
    expect(lines).toEqual(expect.arrayContaining([
      "model openai/gpt, 12 model calls", "repositories server, client", "pipeline fix-bug", "run r1",
      "time 6m model, 2m sandbox, 1m scaffolding", "90% of the budget spent, tier medium", "reserved 6.2 Gi·min",
      "shape mixed: two kinds of work", "sandbox 7 commands, last dotnet test",
    ]));
    expect(lines[0]).toMatch(/^started /);
    expect(detailLines(snap({ status: "success" }), [], { commands: 7 })).not.toContain("sandbox 7 commands");
  });
});

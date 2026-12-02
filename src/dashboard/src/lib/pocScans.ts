import type { PluralKey, T, TextKey } from "@/lib/i18n/translate";

// 2026-12-02-765fe: a revision's code scan and image scan as the server tells them apart — from the recorded verdicts,
// the block stage, the lifted ids and the scan steps of the revision's run. The chain, the revision page, the story's
// marks and the Running tab's line all read this one answer.

export type PocScanStatus = "passed" | "blocked" | "overruled" | "running" | "failed" | "no-report" | "not-run";

export interface PocScanFact {
  status: PocScanStatus | string;
  /** When its result was recorded (ISO); null when unknown. */
  at: string | null;
  /** How many seconds it took; the code scan only. */
  seconds: number | null;
  blocks: number;
  notes: number;
  /** How many findings an overrule lifted. */
  lifted: number;
}

export interface PocScanFacts {
  code: PocScanFact;
  image: PocScanFact;
}

const STATUS: Record<Exclude<PocScanStatus, "overruled">, TextKey> = {
  passed: "pocs.scan.status.passed",
  blocked: "pocs.scan.status.blocked",
  running: "pocs.scan.status.running",
  failed: "pocs.scan.status.failed",
  "no-report": "pocs.scan.status.noReport",
  "not-run": "pocs.scan.status.notRun",
};

const OVERRULED: PluralKey = "pocs.scan.status.overruled";

/** The status in words: "Passed", "Not run: the chain stopped before it". */
export function scanStatusWords(t: T, fact: PocScanFact): string {
  if (fact.status === "overruled") return t(OVERRULED, { count: fact.lifted });
  return fact.status in STATUS ? t(STATUS[fact.status as keyof typeof STATUS]) : fact.status;
}

/** One stage as a short mark for the History rows: "Code ✓", "Image ✓ 2 notes", "Image not run". */
export function scanMark(t: T, stage: "code" | "image", fact: PocScanFact): string {
  const name = t(stage === "code" ? "pocs.scan.mark.code" : "pocs.scan.mark.image");
  const notes = fact.notes > 0 ? ` ${t("pocs.scan.notes", { count: fact.notes })}` : "";
  if (fact.status === "passed") return `${name} ✓${notes}`;
  if (fact.status === "blocked") return `${name} ✗ ${t("pocs.scan.blocks", { count: fact.blocks })}`;
  return `${name} ${scanStatusWords(t, fact).toLowerCase()}${notes}`;
}

const SETTLED = new Set(["passed", "overruled"]);

/** The Running tab's line for the live revision: "Last scan: nothing blocks · 2 notes"; a stage that did not pass or was
 *  not overruled ("Image no scan report") is named instead, so the line never claims more than was recorded. */
export function lastScanLine(t: T, scans: PocScanFacts): string {
  if (!SETTLED.has(scans.code.status) || !SETTLED.has(scans.image.status))
    return `${scanMark(t, "code", scans.code)} · ${scanMark(t, "image", scans.image)}`;
  const lifted = scans.code.lifted + scans.image.lifted;
  const notes = scans.code.notes + scans.image.notes;
  const head = lifted > 0 ? t("pocs.scan.last.overruled", { count: lifted }) : t("pocs.scan.last.clean");
  return notes > 0 ? `${head} · ${t("pocs.scan.notes", { count: notes })}` : head;
}

/** How a scan stage looks in the revision's chain. */
export function scanLook(fact: PocScanFact): "done" | "running" | "pending" | "bad" | "warn" {
  if (fact.status === "passed" || fact.status === "overruled") return "done";
  if (fact.status === "blocked" || fact.status === "failed") return "bad";
  if (fact.status === "running") return "running";
  return fact.status === "no-report" ? "warn" : "pending";
}

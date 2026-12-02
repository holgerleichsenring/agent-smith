"use client";

import { useDateLocale, useT } from "@/hooks/useT";
import type { PocScanFinding } from "@/lib/pocsApi";
import { scanStatusWords, type PocScanFact } from "@/lib/pocScans";
import { cn } from "@/lib/utils";
import { tookWords } from "../story/chainWords";
import { BlockingFinding } from "./BlockingFinding";
import { ScanNotes } from "./ScanNotes";

// 2026-12-02-765fe: one scan of a revision — the code scan or the image scan — with its status, when it ran and how long,
// what it found: the blocking findings first, then its notes by severity. The image scan runs inside the build pipeline,
// so its time is the pipeline's and the section links it.

const SEVERITY = ["critical", "high", "medium", "moderate", "low", "note", "info"];

function bySeverity(notes: PocScanFinding[]): PocScanFinding[] {
  const rank = (note: PocScanFinding) => {
    const at = SEVERITY.findIndex((word) => `${note.title} ${note.kind} ${note.ruleId}`.toLowerCase().includes(word));
    return at < 0 ? SEVERITY.length : at;
  };
  return [...notes].sort((a, b) => rank(a) - rank(b));
}

export function ScanSection({ stage, fact, blocks, notes, pipelineUrl }: {
  stage: "code" | "image"; fact: PocScanFact; blocks: PocScanFinding[]; notes: PocScanFinding[]; pipelineUrl?: string | null;
}) {
  const t = useT();
  const locale = useDateLocale();
  const tone = fact.status === "blocked" || fact.status === "failed" ? "bad" : fact.status === "passed" || fact.status === "overruled" ? "ok" : "run";
  const id = `poc-scan-${stage}`;
  return (
    <section className="poc-box poc-scan" id={id} data-testid={id} data-status={fact.status}>
      <h2>
        {t(stage === "code" ? "pocs.scan.code" : "pocs.scan.image")}{" "}
        <span className={cn("poc-badge", tone)} data-testid={`${id}-status`}><span className="poc-badge-dot" aria-hidden="true" />{scanStatusWords(t, fact)}</span>
      </h2>
      <p className="poc-meta" data-testid={`${id}-when`}>
        {fact.at && t("pocs.scan.ranAt", { at: new Date(fact.at).toLocaleString(locale, { dateStyle: "medium", timeStyle: "short" }) })}
        {fact.at && fact.seconds !== null && <> · {t("pocs.scan.took", { took: tookWords(t, fact.seconds) })}</>}
        {fact.status === "not-run" && t("pocs.scan.notRun.why")}
        {fact.status === "no-report" && t("pocs.scan.noReport.why")}
        {stage === "image" && fact.status !== "not-run" && <> {t("pocs.scan.inPipeline")}</>}
        {stage === "image" && pipelineUrl && <> <a href={pipelineUrl} target="_blank" rel="noreferrer">{t("pocs.scan.pipelineLink")} ↗</a></>}
      </p>
      {blocks.map((finding) => <BlockingFinding key={finding.id} finding={finding} />)}
      {fact.status === "passed" && blocks.length === 0 && notes.length === 0 && (
        <p className="poc-meta" data-testid={`${id}-nothing`}>{t("pocs.scan.nothing")}</p>
      )}
      <ScanNotes notes={bySeverity(notes)} open={blocks.length === 0} testId={`${id}-notes`} />
    </section>
  );
}

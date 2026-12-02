"use client";

import Link from "next/link";
import { relativeAgo } from "@/components/jobs/RunStats";
import { useT } from "@/hooks/useT";
import type { T } from "@/lib/i18n/translate";
import { pocChain } from "@/lib/pocChain";
import { pocRevisionPagePath, pocRolloutPagePath } from "@/lib/pocRevisionPath";
import { scanMark } from "@/lib/pocScans";
import type { PocDetail, PocRevisionRow } from "@/lib/pocsApi";
import { gistOf } from "../story/chainWords";
import type { RunAct } from "./actRefusal";

// 2026-12-02-29a3b: the Deployments section — one row per revision, newest first: the revision (LIVE on the one that
// runs), where it got to, its source commit, who imported it and what it changed, when, its two scans, and one action.
// The revision link stretches over the row, so a click anywhere opens the revision's page with its story, its scans and
// its audit; the action sits above it. It replaces History's story and audit list (765fd).

export type DeploymentAction =
  | { kind: "retry" } | { kind: "rollback" } | { kind: "findings"; href: string } | { kind: "why"; href: string } | null;

/** The one action a row offers: Retry where the server offers it, else Roll back where allowed, else the way to why it
 *  stopped — a blocked revision's findings, any other stopped revision's run. */
export function deploymentAction(poc: PocDetail, row: PocRevisionRow, stopped: boolean): DeploymentAction {
  if (poc.retryRevision === row.number) return { kind: "retry" };
  if (row.mayRollBack && poc.acts.rollback) return { kind: "rollback" };
  if (row.state === "blocked") return { kind: "findings", href: pocRevisionPagePath(poc.id, row.number) };
  if (stopped) return { kind: "why", href: row.runId ? pocRolloutPagePath(poc.id, row.runId) : pocRevisionPagePath(poc.id, row.number) };
  return null;
}

/** Who imported it and what it changed: "Ann · 14 files", "Ann · first import". */
export function byWords(t: T, row: PocRevisionRow): string {
  const what = row.firstImport ? t("pocs.deployments.firstImport")
    : row.changedFiles != null ? t("pocs.deployments.files", { count: row.changedFiles }) : null;
  return [row.by, what].filter((part): part is string => !!part).join(" · ");
}

export function DeploymentsTable({ poc, revisions, busy, onAct, onRetry }: {
  poc: PocDetail; revisions: PocRevisionRow[]; busy: boolean; onAct: RunAct; onRetry: (revision: number) => void;
}) {
  const t = useT();
  return (
    <section className="poc-box poc-deployments" data-testid="poc-deployments" aria-label={t("pocs.sections.deployments")}>
      {revisions.length === 0 ? <p className="poc-meta" data-testid="poc-deployments-none">{t("pocs.deployments.none")}</p> : (
        <>
          <div className="poc-dep-row poc-dep-head" aria-hidden="true">
            <span>{t("pocs.deployments.revision")}</span><span>{t("pocs.deployments.status")}</span>
            <span>{t("pocs.deployments.source")}</span><span>{t("pocs.deployments.by")}</span>
            <span>{t("pocs.deployments.when")}</span><span>{t("pocs.deployments.scans")}</span><span />
          </div>
          {revisions.map((row) => <DeploymentRow key={row.number} poc={poc} row={row} busy={busy} onAct={onAct} onRetry={onRetry} />)}
        </>
      )}
    </section>
  );
}

function DeploymentRow({ poc, row, busy, onAct, onRetry }: {
  poc: PocDetail; row: PocRevisionRow; busy: boolean; onAct: RunAct; onRetry: (revision: number) => void;
}) {
  const t = useT();
  const id = `poc-deployment-${row.number}`;
  // A revision is on its way while its own run is the PoC's live run (8d8d: never because of an act run).
  const gist = gistOf(t, pocChain(row, null, poc.url), !!row.runId && row.runId === poc.liveRunId);
  const action = deploymentAction(poc, row, gist.tone === "bad");
  return (
    <div className="poc-dep-row" data-testid={id} data-current={row.current ? "true" : undefined}>
      <span className="poc-dep-rev mono">
        <Link href={pocRevisionPagePath(poc.id, row.number)} className="poc-dep-open" data-testid={`${id}-open`}>r{row.number}</Link>
        {row.current && <span className="poc-dep-live" data-testid={`${id}-live`}>{t("pocs.deployments.live")}</span>}
      </span>
      <span className={`poc-dep-status ${gist.tone}`} data-testid={`${id}-status`} data-tone={gist.tone}>
        <span className="poc-dep-dot" aria-hidden="true" />{gist.text}
      </span>
      <span className="poc-dep-source mono" data-testid={`${id}-source`}>{row.commitSha ? row.commitSha.slice(0, 7) : "—"}</span>
      <span className="poc-dep-by" data-testid={`${id}-by`}>{byWords(t, row)}</span>
      <span className="poc-dep-when poc-meta" data-testid={`${id}-when`}>{row.uploadedAt ? relativeAgo(t, row.uploadedAt) : ""}</span>
      <span className="poc-dep-scans" data-testid={`${id}-scans`}>
        {row.scans ? `${scanMark(t, "code", row.scans.code)} · ${scanMark(t, "image", row.scans.image)}` : "—"}
      </span>
      <span className="poc-dep-act">
        {action?.kind === "retry" && (
          <button type="button" className="btn" disabled={busy} data-testid={`${id}-retry`} onClick={() => onRetry(row.number)}>{t("pocs.retry")}</button>
        )}
        {action?.kind === "rollback" && (
          <button type="button" className="btn" disabled={busy} data-testid={`${id}-rollback`}
            onClick={() => void onAct("rollback", { revision: row.number })}>{t("pocs.detail.act.rollback")}</button>
        )}
        {action?.kind === "findings" && (
          <Link className="btn" href={action.href} data-testid={`${id}-findings`}>{t("pocs.deployments.findings")}</Link>
        )}
        {action?.kind === "why" && <Link className="btn" href={action.href} data-testid={`${id}-why`}>{t("pocs.deployments.why")}</Link>}
      </span>
    </div>
  );
}

"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import { useShellScope } from "@/hooks/useShellScope";
import type { PocDetail, PocRevisionRow } from "@/lib/pocsApi";
import { pocRevisionPagePath, pocSectionPath } from "@/lib/pocRevisionPath";
import { lastScanLine } from "@/lib/pocScans";
import { runPath } from "@/lib/runPath";
import { ActButtons } from "./ActButtons";
import { AuditList } from "./AuditList";
import type { RunAct } from "./actRefusal";
import { shortDigest } from "./DesiredState";
import { PocActLive } from "./PocActLive";
import type { ActProgress } from "./useActProgress";

// 2026-12-02-29a3a: the Overview section (the Running tab before; the operator renamed it).
// 2026-12-02-765fd: the Running tab — the running revision's head and its facts (address, image, replicas, readiness,
// source commit, the last act as one line), then the cluster acts. It grew out of DesiredState; the act under way sits
// under the header on every tab, so only its folded line is here.

export function OverviewSection({ poc, revisions, busy, onAct, progress, extra }: {
  poc: PocDetail; revisions: PocRevisionRow[]; busy: boolean; onAct: RunAct; progress: ActProgress; extra?: React.ReactNode;
}) {
  const t = useT();
  const current = revisions.find((row) => row.current) ?? null;
  const others = poc.audit.filter((entry) => entry.revision == null);
  return (
    <div className="poc-tab-panel" data-testid="poc-section-overview">
      <section className="poc-box" data-testid="poc-detail-desired">
        <RevisionHead poc={poc} current={current} />
        <dl className="poc-kv poc-facts">
          <Fact label={t("pocs.running.address")} testId="poc-running-address">
            {poc.url ? <a href={poc.url} target="_blank" rel="noreferrer">{poc.host ?? poc.url} ↗</a> : poc.host ?? t("pocs.card.noHost")}
          </Fact>
          <Fact label={t("pocs.detail.desired.digest")} testId="poc-detail-desired-digest" mono title={poc.desired.imageDigest ?? undefined}>
            {poc.desired.imageDigest ? shortDigest(poc.desired.imageDigest) : t("pocs.detail.none")}
          </Fact>
          <Fact label={t("pocs.detail.desired.replicas")} testId="poc-detail-desired-replicas">{poc.desired.replicas}</Fact>
          <Fact label={t("pocs.detail.desired.readiness")} testId="poc-detail-desired-readiness" mono>
            {poc.desired.readinessPath ?? t("pocs.detail.readiness.tcp")}
          </Fact>
          <Fact label={t("pocs.running.source")} testId="poc-running-source" mono>
            {current?.commitSha ? current.commitSha.slice(0, 7) : t("pocs.detail.none")}
          </Fact>
          <Fact label={t("pocs.running.lastAct")} testId="poc-running-last-act"><LastAct poc={poc} progress={progress} /></Fact>
        </dl>
        {/* 2026-12-02-765fe: what the live revision's scans found, one line to its page. */}
        {current?.scans && (
          <p className="poc-meta" data-testid="poc-running-last-scan">
            {t("pocs.scan.last.label")} {lastScanLine(t, current.scans)}{" "}
            <Link href={pocRevisionPagePath(poc.id, current.number)} data-testid="poc-running-last-scan-link">→</Link>
          </p>
        )}
        {extra}
      </section>
      {/* 2026-12-02-29a3b: under the last act, what happened to the PoC with no revision of its own; the rest is on each
          revision's page. */}
      {others.length > 0 && <AuditList pocId={poc.id} audit={others} title={t("pocs.audit.others")} />}
      <ActButtons poc={poc} busy={busy} onAct={onAct} progress={progress} />
    </div>
  );
}

function RevisionHead({ poc, current }: { poc: PocDetail; current: PocRevisionRow | null }) {
  const t = useT();
  return (
    <div className="poc-running-head" data-testid="poc-running-head">
      <h2 data-testid="poc-detail-desired-revision">
        {/* 2026-12-02-7754: a pending delete cleared the desired revision; the revisions themselves are kept. */}
        {poc.desired.revision !== null ? t("pocs.rollout.revision", { revision: poc.desired.revision })
          : poc.deletePending ? t("pocs.running.deletePending") : t("pocs.running.noRevision")}
      </h2>
      {/* 2026-12-02-29a3b: the running revision's story is its page; without one, the Deployments. */}
      <Link href={current ? pocRevisionPagePath(poc.id, current.number) : pocSectionPath(poc.id, "deployments")} data-testid="poc-running-story">{t("pocs.running.story")} →</Link>
      {current?.uploadedAt && <span className="poc-meta">{t("pocs.running.uploaded", { at: new Date(current.uploadedAt).toLocaleString() })}</span>}
    </div>
  );
}

function LastAct({ poc, progress }: { poc: PocDetail; progress: ActProgress }) {
  const t = useT();
  const full = useShellScope() === "full";
  const card = progress.card;
  return (
    <>
      {card === null && <span className="poc-meta">{t("pocs.detail.none")}</span>}
      {card?.kind === "pending" || (card?.kind === "run" && card.run.outcome === "running")
        ? <span className="poc-meta" data-testid="poc-running-last-act-above">{t("pocs.running.lastActAbove")}</span>
        : card?.kind === "run" && (
          <PocActLive key={card.run.runId} pocId={poc.id} card={card} version={poc} blocked acts={poc.acts} onRetry={() => undefined} show="folded" />
        )}
      {poc.lastRunId && full && (
        <> <Link href={runPath(poc.lastRunId)} data-testid="poc-detail-last-run">{t("pocs.card.lastRun")} →</Link></>
      )}
    </>
  );
}

function Fact({ label, testId, mono, title, children }: {
  label: string; testId: string; mono?: boolean; title?: string; children: React.ReactNode;
}) {
  return (
    <div>
      <dt>{label}</dt>
      <dd className={mono ? "mono" : undefined} title={title} data-testid={testId}>{children}</dd>
    </div>
  );
}

"use client";

import { useDateLocale, useT } from "@/hooks/useT";
import type { PocAuditEntry, PocDetail, PocRevisionRow } from "@/lib/pocsApi";
import type { RunAct } from "./actRefusal";

// 2026-12-02-765fb: a PoC whose deployment was deleted says when and by whom (its newest 'deleted' or 'expired' audit
// entry) and offers to deploy its newest deployed revision again — the rollback act, the one deploy path from here. A PoC
// that never deployed a revision says Delete PoC is the way to clean it up. While it is expired the lifetime banner says to
// extend it first; without its address the address must change first (the server refuses the redeploy, so none is offered).

/** The newest audit entry that ended the deployment, or null. */
export function undeployedBy(audit: PocAuditEntry[]): PocAuditEntry | null {
  return [...audit].reverse().find((entry) => entry.act === "deleted" || entry.act === "expired") ?? null;
}

/** Whether any revision was ever deployed (healthy, or committed without Argo CD following it). */
export function everDeployed(revisions: PocRevisionRow[]): boolean {
  return revisions.some((row) => row.rolloutState !== null && row.rolloutState !== "failed");
}

/** The newest revision the server lets the caller deploy again, or null. */
export function redeployRevision(revisions: PocRevisionRow[]): number | null {
  return revisions.find((row) => row.mayRollBack)?.number ?? null;
}

export function UndeployedBanner({ poc, revisions, busy, onAct }: {
  poc: PocDetail; revisions: PocRevisionRow[]; busy: boolean; onAct: RunAct;
}) {
  const t = useT();
  const locale = useDateLocale();
  const entry = undeployedBy(poc.audit);
  const revision = redeployRevision(revisions);
  const when = entry && new Date(entry.at).toLocaleString(locale, { day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" });
  return (
    <section className="poc-alert poc-undeployed" role="status" data-testid="poc-detail-undeployed">
      <h2>{entry ? t("pocs.undeployed.when", { when: when!, who: entry.actor }) : t("pocs.undeployed.unknown")}</h2>
      <p>{t("pocs.undeployed.help")}</p>
      {revision !== null ? (
        <div className="poc-bar">
          <button type="button" className="btn" disabled={busy} data-testid="poc-detail-redeploy"
            onClick={() => void onAct("rollback", { revision })}>
            {t("pocs.undeployed.redeploy", { revision })}
          </button>
        </div>
      ) : poc.mayAct && !everDeployed(revisions) && (
        <p className="poc-meta" data-testid="poc-detail-undeployed-none">{t("pocs.undeployed.noRevision")}</p>
      )}
    </section>
  );
}

"use client";

import type { ReactNode } from "react";
import { useLanguage, useT } from "@/hooks/useT";
import type { PocDetail, PocLifetime } from "@/lib/pocsApi";
import { pocDate } from "../pocDate";
import { ExtendButton } from "./LifetimePanel";

// 2026-11-23-c81ee: the dashboard notice is the reminder channel. While the window is open it says when the PoC
// expires and how many days are left. 2026-12-02-765fc: once it expired, that its deployment is deleted (or was) and the
// PoC stays. Extend shows when the server says the caller may; Delete when the PoC's state admits it. The detail page
// posts the seen reminder; this banner only shows it.

type ExpiredKind = "deployed" | "undeployed" | "neverRan";

const EXPIRED_WHY = {
  deployed: "pocs.detail.banner.expiredDeployed",
  undeployed: "pocs.detail.banner.expiredUndeployed",
  neverRan: "pocs.detail.banner.expiredNeverRan",
} as const;

/** 2026-12-02-765fc: what expiry means for this PoC — only a deployed one has a deployment the next check deletes. */
function expiredKind(poc: PocDetail): ExpiredKind {
  if (poc.state === "undeployed") return "undeployed";
  const deployed = (poc.state === "ready" || poc.state === "stopped" || poc.state === "failed" || poc.state === "deployed") && !poc.deletePending;
  return deployed ? "deployed" : "neverRan";
}

export function LifetimeBanner({ poc, lifetime, busy, onExtend, onDelete, children }: {
  poc: PocDetail; lifetime: PocLifetime; busy: boolean; onExtend: () => void; onDelete: () => void; children?: ReactNode;
}) {
  const t = useT();
  const language = useLanguage();
  if (!lifetime.windowOpen && !lifetime.expired) return null;
  const date = pocDate(lifetime.expiresAt, language);
  return (
    <section className={`poc-alert poc-life-banner${lifetime.expired ? " expired" : ""}`} role="status"
      data-testid="poc-detail-banner" data-lifetime={lifetime.expired ? "expired" : "expiring"}>
      {lifetime.expired ? (
        <>
          <h2>{t("pocs.detail.banner.expired", { name: poc.title, date })}</h2>
          <p data-testid="poc-detail-banner-why">
            {t(EXPIRED_WHY[expiredKind(poc)])}
            {expiredKind(poc) === "deployed" && !poc.acts.start && <>{" "}{t("pocs.detail.banner.startAfterExtend")}</>}
          </p>
        </>
      ) : (
        <>
          <h2>{t("pocs.detail.banner.expiring", { name: poc.title, date, count: lifetime.daysLeft })}</h2>
          <p>{t("pocs.detail.banner.expiringHelp")}</p>
        </>
      )}
      {(lifetime.mayExtend || (lifetime.expired && poc.acts.delete)) && (
        <div className="poc-bar">
          {lifetime.mayExtend && <ExtendButton busy={busy} onExtend={onExtend} testId="poc-detail-banner-extend" />}
          {lifetime.expired && poc.acts.delete && (
            <button type="button" className="btn danger" disabled={busy} data-testid="poc-detail-banner-delete" onClick={onDelete}>
              {t("pocs.detail.act.delete")}
            </button>
          )}
        </div>
      )}
      {children}
    </section>
  );
}

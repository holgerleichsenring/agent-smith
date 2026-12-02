"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import { pocDetailPagePath, pocRevisionPagePath } from "@/lib/pocRevisionPath";
import type { PocRow } from "@/lib/pocsApi";
import { runPath } from "@/lib/runPath";
import { useShellScope } from "@/hooks/useShellScope";
import { PocFailureLine } from "./PocFailureLine";
import { PocPicture } from "./PocPicture";
import { pocDot } from "./pocStates";
import { PocStateLabel } from "./PocStateLabel";

// 2026-11-23-933da: one PoC as a card — its name, its address, its state with a dot, who owns it and its last run.
// 2026-11-23-c81ed: the name links to the PoC's detail page, where its lifecycle acts are.
// 2026-11-23-933dc: a blocked PoC links to its latest revision's page, which says why.
// 2026-11-23-c81ee: a badge while its reminder window is open ("Expires in N days") and once it expired.
// 2026-12-01-7cfbb: the last run links the generic run page only for a caller the whole shell is for.
// 2026-12-01-b518b: a failed last run is said with its sentence.
// 2026-12-01-b518c: its picture (the owner's, or the built-in app icon) in place of the grey placeholder block.
// 2026-12-01-9351b: 'Shared with you' when the caller works on it as a co-maker.

export function PocCard({ poc }: { poc: PocRow }) {
  const t = useT();
  const full = useShellScope() === "full";
  return (
    <article className="poc-card" data-testid={`poc-card-${poc.id}`} data-state={poc.state}>
      <PocPicture pocId={poc.id} version={poc.imageVersion} name={poc.title} size={56} className="poc-pic" />
      <div className="poc-body">
        <h2 className="poc-name">
          <Link href={pocDetailPagePath(poc.id)} data-testid={`poc-card-${poc.id}-detail`}>{poc.title}</Link>
        </h2>
        {/* 2026-12-01-7cfbc: the address opens the PoC once it is ready (the server's url). */}
        <div className="poc-host">
          {poc.url
            ? <a href={poc.url} target="_blank" rel="noreferrer" data-testid={`poc-card-${poc.id}-url`}>{poc.host ?? poc.url} ↗</a>
            : poc.host ?? t("pocs.card.noHost")}
        </div>
        <div className="poc-state">
          <span className={`poc-dot ${pocDot(poc.state)}`} aria-hidden="true" />
          <PocStateLabel state={poc.state} />
          <span className="poc-owner">{t("pocs.card.owner", { owner: poc.ownerName })}</span>
          {poc.sharedWithYou && (
            <span className="poc-badge ok poc-shared" data-testid={`poc-card-${poc.id}-shared`}>{t("pocs.card.shared")}</span>
          )}
          {poc.lifetime?.expired ? (
            <span className="poc-badge bad poc-life" data-testid={`poc-card-${poc.id}-lifetime`} data-lifetime="expired">
              {t("pocs.card.expired")}
            </span>
          ) : poc.lifetime?.windowOpen ? (
            <span className="poc-badge run poc-life" data-testid={`poc-card-${poc.id}-lifetime`} data-lifetime="expiring">
              {t("pocs.card.expiresIn", { count: poc.lifetime.daysLeft })}
            </span>
          ) : null}
        </div>
        {poc.lastFailure && <PocFailureLine pocId={poc.id} failure={poc.lastFailure} testId={`poc-card-${poc.id}-failure`} />}
        {poc.state === "blocked" && poc.latestRevision != null && (
          <Link className="poc-why" href={pocRevisionPagePath(poc.id, poc.latestRevision)} data-testid={`poc-card-${poc.id}-why`}>
            {t("pocs.card.whyBlocked")} →
          </Link>
        )}
        {/* 2026-12-01-b518d: the technical key in small type beneath the address. */}
        <div className="poc-key mono" data-testid={`poc-card-${poc.id}-key`}>{poc.name}</div>
        <div className="poc-foot">
          <span className="poc-project">{poc.project}</span>
          {poc.lastRunId && full
            ? <Link href={runPath(poc.lastRunId)} data-testid={`poc-card-${poc.id}-run`}>{t("pocs.card.lastRun")} →</Link>
            : !poc.lastRunId && <span>{t("pocs.card.noRun")}</span>}
        </div>
      </div>
    </article>
  );
}

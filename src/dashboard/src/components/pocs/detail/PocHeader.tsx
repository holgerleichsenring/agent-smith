"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import type { PocDetail } from "@/lib/pocsApi";
import { runPath } from "@/lib/runPath";
import { pocNewVersionPath } from "@/lib/pocRevisionPath";
import { useShellScope } from "@/hooks/useShellScope";
import { pocDot } from "../pocStates";
import { PocStateLabel } from "../PocStateLabel";
import { PocPicture } from "../PocPicture";
import { PocImageSetting } from "./PocImageSetting";
import { PocNamingSetting } from "./PocNamingSetting";
import { InfoTip } from "@/components/config/InfoTip";

// 2026-11-23-c81ed: the PoC's name, its address (a link once it has one), its state with its dot, a delete that has
// not settled yet, its owner and its last run (2026-12-01-7cfbb: a generic run page, so only for a caller the whole
// shell is for).

const POCS_LIST_PATH = "/pocs";

/** 2026-12-01-7adea: whether the page offers a new version — who may act on a live PoC whose delete is not pending; the
 *  server's replace checks the same again. */
export function mayUploadVersion(poc: PocDetail): boolean {
  return poc.mayAct && !poc.deletePending && poc.state !== "deleted" && poc.state !== "refused";
}

export function PocHeader({ poc, onImageChanged }: { poc: PocDetail; onImageChanged: () => void }) {
  // onImageChanged: the page reads itself again — after a picture, title or address change.
  const t = useT();
  const full = useShellScope() === "full";
  return (
    <>
      <div className="poc-crumb"><Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link> / {poc.title}</div>
      <div className="m-head poc-detail-head" data-testid="poc-detail-header">
        {/* 2026-12-01-b518c: its picture, and for who may act on it the way to give or take it. */}
        <div className="poc-detail-pic">
          <PocPicture pocId={poc.id} version={poc.imageVersion} name={poc.title} size={64} className="poc-pic" />
          {poc.mayAct && <PocImageSetting pocId={poc.id} hasImage={!!poc.imageVersion} onChanged={onImageChanged} />}
        </div>
        <div>
          <h1 className="poc-rev-title">
            <span data-testid="poc-detail-title">{poc.title}</span>
            <span className="poc-detail-state" data-testid="poc-detail-state" data-state={poc.state}>
              <span className={`poc-dot ${pocDot(poc.state)}`} aria-hidden="true" />
              <PocStateLabel state={poc.state} />
            </span>
            {poc.deletePending && (
              <span className="poc-badge run" data-testid="poc-detail-delete-pending">
                <span className="poc-badge-dot" aria-hidden="true" />{t("pocs.detail.deletePending")}
              </span>
            )}
          </h1>
          <div className="msub mono" data-testid="poc-detail-host">
            {poc.url
              ? <a href={poc.url} target="_blank" rel="noreferrer" data-testid="poc-detail-url">{poc.host ?? poc.url} ↗</a>
              : poc.host ?? t("pocs.card.noHost")}
          </div>
          {/* 2026-12-01-b518d: the technical key beneath — fixed, it names the branch, namespace, file and image. */}
          <div className="poc-meta" data-testid="poc-detail-key">
            {t("pocs.naming.key", { key: poc.name })} <InfoTip text={t("pocs.naming.key.info")} label={t("pocs.naming.key.label")} />
          </div>
          {poc.mayAct && <PocNamingSetting key={`${poc.title}/${poc.address}`} poc={poc} onChanged={onImageChanged} />}
          {/* 2026-12-01-7adea: the next version of THIS PoC — the import flow bound to it. */}
          {mayUploadVersion(poc) && (
            <div className="poc-naming">
              <Link className="btn" href={pocNewVersionPath(poc.id)} data-testid="poc-detail-new-version">{t("pocs.detail.newVersion")}</Link>
            </div>
          )}
          <div className="poc-meta">
            {t("pocs.card.owner", { owner: poc.ownerName })} · <span className="mono">{poc.project}</span>
            {poc.lastRunId && full && (
              <>{" · "}<Link href={runPath(poc.lastRunId)} data-testid="poc-detail-last-run">{t("pocs.card.lastRun")} →</Link></>
            )}
          </div>
        </div>
      </div>
    </>
  );
}

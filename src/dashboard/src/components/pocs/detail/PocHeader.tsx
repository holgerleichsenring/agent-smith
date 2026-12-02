"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import type { PocDetail } from "@/lib/pocsApi";
import { pocNewVersionPath } from "@/lib/pocRevisionPath";
import { pocDot } from "../pocStates";
import { PocStateLabel } from "../PocStateLabel";
import { PocPicture } from "../PocPicture";

// 2026-11-23-c81ed: the PoC's name, its address, its state with its dot, a delete that has not settled yet and its owner.
// 2026-12-01-e317: Upload new version is the page's one primary button, at the header's right.
// 2026-12-02-765fd: the header every tab shares — picture, title, state with the running revision, address, owner and the
// days left; Open ↗ beside the primary. The edits (title, address, picture) moved to Settings, the technical name with
// them; the project to People; the last-run link to the Running tab's last act.

const POCS_LIST_PATH = "/pocs";

/** 2026-12-01-7adea: whether the page offers a new version — who may act on a live PoC whose delete is not pending; the
 *  server's replace checks the same again. 2026-12-02-765fb: a PoC that is not deployed takes one too. */
export function mayUploadVersion(poc: PocDetail): boolean {
  return poc.mayAct && !poc.deletePending && poc.state !== "refused";
}

/** 2026-12-01-e317: whether the page offers the PoC's edits (title, address, picture) — who may act on a PoC whose
 *  deployment is not being deleted. */
export function mayEditHeader(poc: PocDetail): boolean {
  return poc.mayAct && !poc.deletePending;
}

export function PocHeader({ poc }: { poc: PocDetail }) {
  const t = useT();
  const days = poc.lifetime && !poc.lifetime.expired ? poc.lifetime.daysLeft : null;
  return (
    <>
      <div className="poc-crumb"><Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link> / {poc.title}</div>
      <div className="m-head poc-detail-head" data-testid="poc-detail-header">
        <div className="poc-detail-pic">
          <PocPicture pocId={poc.id} version={poc.imageVersion} name={poc.title} size={64} className="poc-pic" />
        </div>
        <div className="poc-detail-main">
          <h1 className="poc-rev-title">
            <span data-testid="poc-detail-title">{poc.title}</span>
            <span className="poc-detail-state" data-testid="poc-detail-state" data-state={poc.state}>
              <span className={`poc-dot ${pocDot(poc.state)}`} aria-hidden="true" />
              <PocStateLabel state={poc.state} />
              {poc.state !== "undeployed" && poc.desired.revision !== null && (
                <span className="poc-meta" data-testid="poc-detail-state-revision">
                  {" · "}{t("pocs.rollout.revision", { revision: poc.desired.revision })}
                </span>
              )}
            </span>
            {poc.deletePending && (
              <span className="poc-badge run" data-testid="poc-detail-delete-pending">
                <span className="poc-badge-dot" aria-hidden="true" />{t("pocs.detail.deletePending")}
              </span>
            )}
          </h1>
          <div className="poc-meta poc-detail-host" data-testid="poc-detail-host">
            <span className="mono">{poc.host ?? t("pocs.card.noHost")}</span>
            {" · "}{t("pocs.card.owner", { owner: poc.ownerName })}
            {days !== null && <>{" · "}<span data-testid="poc-detail-days-left">{t("pocs.detail.lifetime.daysLeft", { count: days })}</span></>}
          </div>
        </div>
        <div className="poc-detail-cta">
          {poc.url && (
            <a className="btn" href={poc.url} target="_blank" rel="noreferrer" data-testid="poc-detail-url">{t("pocs.header.open")} ↗</a>
          )}
          {/* 2026-12-01-7adea: the next version of THIS PoC — the import flow bound to it; the page's one primary. */}
          {mayUploadVersion(poc) && (
            <Link className="btn primary" href={pocNewVersionPath(poc.id)} data-testid="poc-detail-new-version">{t("pocs.detail.newVersion")}</Link>
          )}
        </div>
      </div>
    </>
  );
}

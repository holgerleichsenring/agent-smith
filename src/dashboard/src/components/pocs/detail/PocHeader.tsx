"use client";

import Link from "next/link";
import { useState } from "react";
import { useT } from "@/hooks/useT";
import type { PocDetail } from "@/lib/pocsApi";
import { runPath } from "@/lib/runPath";
import { pocNewVersionPath } from "@/lib/pocRevisionPath";
import { useShellScope } from "@/hooks/useShellScope";
import { pocDot } from "../pocStates";
import { PocStateLabel } from "../PocStateLabel";
import { PocPicture } from "../PocPicture";
import { PocImageSetting } from "./PocImageSetting";
import { EditPencil, PocNamingSetting, type NamingEdit } from "./PocNamingSetting";
import { InfoTip } from "@/components/config/InfoTip";

// 2026-11-23-c81ed: the PoC's name, its address (a link once it has one), its state with its dot, a delete that has
// not settled yet, its owner and its last run (2026-12-01-7cfbb: a generic run page, so only for a caller the whole
// shell is for).
// 2026-12-01-e317: actions weighted by use — the rare edits are small pencils beside the title and the address and a
// click on the picture; Upload new version is the page's one primary button, at the header's right.

const POCS_LIST_PATH = "/pocs";

/** 2026-12-01-7adea: whether the page offers a new version — who may act on a live PoC whose delete is not pending; the
 *  server's replace checks the same again. 2026-12-02-765fb: a PoC that is not deployed takes one too. */
export function mayUploadVersion(poc: PocDetail): boolean {
  return poc.mayAct && !poc.deletePending && poc.state !== "refused";
}

/** 2026-12-01-e317: whether the header offers its edits (title, address, picture) — who may act on a PoC whose deployment
 *  is not being deleted. */
export function mayEditHeader(poc: PocDetail): boolean {
  return poc.mayAct && !poc.deletePending;
}

export function PocHeader({ poc, onImageChanged }: { poc: PocDetail; onImageChanged: () => void }) {
  // onImageChanged: the page reads itself again — after a picture, title or address change.
  const t = useT();
  const full = useShellScope() === "full";
  const [editing, setEditing] = useState<NamingEdit | null>(null);
  const edit = mayEditHeader(poc);
  const picture = <PocPicture pocId={poc.id} version={poc.imageVersion} name={poc.title} size={64} className="poc-pic" />;
  return (
    <>
      <div className="poc-crumb"><Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link> / {poc.title}</div>
      <div className="m-head poc-detail-head" data-testid="poc-detail-header">
        {/* 2026-12-01-b518c: its picture, and for who may act on it the way to give or take it. */}
        <div className="poc-detail-pic">
          {edit
            ? <PocImageSetting pocId={poc.id} hasImage={!!poc.imageVersion} onChanged={onImageChanged}>{picture}</PocImageSetting>
            : picture}
        </div>
        <div className="poc-detail-main">
          <h1 className="poc-rev-title">
            <span data-testid="poc-detail-title">{poc.title}</span>
            {edit && <EditPencil label={t("pocs.naming.editTitle")} onClick={() => setEditing("title")} testId="poc-naming-edit-title" />}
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
          <div className="msub mono poc-detail-host" data-testid="poc-detail-host">
            {poc.url
              ? <a href={poc.url} target="_blank" rel="noreferrer" data-testid="poc-detail-url">{poc.host ?? poc.url} ↗</a>
              : poc.host ?? t("pocs.card.noHost")}
            {edit && <EditPencil label={t("pocs.naming.editAddress")} onClick={() => setEditing("address")} testId="poc-naming-edit-address" />}
          </div>
          {editing && (
            <PocNamingSetting key={`${editing}/${poc.title}/${poc.address}`} poc={poc} editing={editing}
              onClose={() => setEditing(null)} onChanged={onImageChanged} />
          )}
          <div className="poc-meta">
            {t("pocs.card.owner", { owner: poc.ownerName })} · <span className="mono">{poc.project}</span>
            {poc.lastRunId && full && (
              <>{" · "}<Link href={runPath(poc.lastRunId)} data-testid="poc-detail-last-run">{t("pocs.card.lastRun")} →</Link></>
            )}
            {/* 2026-12-01-b518d: the technical key — fixed, it names the branch, namespace, file and image. */}
            {" · "}
            <span className="poc-key-inline" data-testid="poc-detail-key">
              {t("pocs.naming.key.inline")} <span className="mono">{poc.name}</span>{" "}
              <InfoTip text={t("pocs.naming.key.info")} label={t("pocs.naming.key.label")} />
            </span>
          </div>
        </div>
        {/* 2026-12-01-7adea: the next version of THIS PoC — the import flow bound to it; the page's one primary. */}
        {mayUploadVersion(poc) && (
          <div className="poc-detail-cta">
            <Link className="btn primary" href={pocNewVersionPath(poc.id)} data-testid="poc-detail-new-version">{t("pocs.detail.newVersion")}</Link>
          </div>
        )}
      </div>
    </>
  );
}

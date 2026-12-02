"use client";

import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import type { PocDetail } from "@/lib/pocsApi";
import type { RunAct } from "./actRefusal";
import { ACT_LABEL } from "./actRunWords";
import { DeleteDialog, type DeleteAct } from "./DeleteDialog";
import type { ActProgress } from "./useActProgress";

// 2026-12-01-e317: deleting sits apart at the end of the rail in a red-bordered danger zone, shown to who may act on a
// PoC. The detail page holds which dialog is open, since the expiry banner opens one too.
// 2026-12-02-765fb: two rows, each with its own title confirmation (DeleteDialog per act) — Delete deployment while the PoC
// has one, and Delete PoC.
// 2026-12-02-7754: both rows wait while an act or another run of the PoC is under way, saying for what, as the cluster acts
// do; the row of the act under way says it runs and points to its card. The zone shows while a delete is pending too, so a
// failed delete can be started again.

/** 2026-12-01-e317: whether the page shows the danger zone. */
export function mayShowDeleteZone(poc: PocDetail): boolean {
  return poc.mayAct;
}

const ROWS: { act: DeleteAct; title: TextKey; help: TextKey; open: TextKey }[] = [
  { act: "delete", title: "pocs.detail.danger.delete.title", help: "pocs.detail.danger.delete.help", open: "pocs.detail.danger.delete.open" },
  { act: "remove", title: "pocs.detail.danger.remove.title", help: "pocs.detail.danger.remove.help", open: "pocs.detail.danger.remove.open" },
];

/** Delete deployment is offered while there is a deployment to delete: not for a PoC that is not deployed. */
function hasDeployment(poc: PocDetail): boolean {
  return poc.acts.delete || poc.state !== "undeployed";
}

export function DeleteZone({ poc, busy, progress, onAct, deleting, setDeleting }: {
  poc: PocDetail; busy: boolean; progress: ActProgress; onAct: RunAct; deleting: DeleteAct | null;
  setDeleting: (act: DeleteAct | null) => void;
}) {
  const t = useT();
  if (!mayShowDeleteZone(poc)) return null;
  const { busyAct, otherRun } = progress;
  const waits = busy || !!busyAct || otherRun;
  const rows = ROWS.filter((row) => row.act === "remove" || hasDeployment(poc));
  const line = (act: DeleteAct) => {
    if (busyAct === act) {
      return <>{t("pocs.act.runningNow")} <a href="#poc-act-live">{t("pocs.detail.danger.progress")}</a></>;
    }
    if (busyAct) return t("pocs.act.waits", { act: t(ACT_LABEL[busyAct]) });
    return otherRun ? t("pocs.act.waitsRun") : null;
  };
  return (
    <section className="poc-box poc-danger" aria-labelledby="poc-danger-title" data-testid="poc-detail-danger">
      <h2 id="poc-danger-title">{t("pocs.detail.danger.title")}</h2>
      {rows.map(({ act, title, help, open }) => {
        const said = line(act);
        return (
          <div key={act} className="poc-danger-row" data-testid={`poc-detail-danger-${act}`}>
            {deleting === act && poc.acts[act] ? (
              <DeleteDialog act={act} name={poc.title || poc.name} busy={busy} waits={waits} onAct={onAct} onClose={() => setDeleting(null)} />
            ) : (
              <>
                <h3>{t(title)}</h3>
                <p>{t(help)}</p>
                <button type="button" className="btn danger" disabled={waits || !poc.acts[act]} data-testid={`poc-detail-act-${act}`}
                  aria-describedby={said ? `poc-danger-line-${act}` : undefined} onClick={() => setDeleting(act)}>
                  {t(open)}
                </button>
              </>
            )}
            {said && (
              <p className="poc-meta" role="status" id={`poc-danger-line-${act}`} data-testid={`poc-detail-danger-${act}-line`}>{said}</p>
            )}
          </div>
        );
      })}
    </section>
  );
}

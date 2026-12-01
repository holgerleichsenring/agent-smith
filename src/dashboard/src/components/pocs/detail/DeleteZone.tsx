"use client";

import { useT } from "@/hooks/useT";
import type { PocDetail } from "@/lib/pocsApi";
import type { RunAct } from "./actRefusal";
import { DeleteDialog } from "./DeleteDialog";

// 2026-12-01-e317: deleting is the rarest act and the one that cannot be undone, so it sits apart at the end of the rail
// in a red-bordered danger zone. Shown to who may act on a PoC whose delete is not pending; the button opens the
// DeleteDialog (title confirmation, 2026-12-01-7adec) in its place. The detail page holds whether it is open, since the
// expiry banner opens the dialog too.

/** 2026-12-01-e317: whether the page shows the danger zone. */
export function mayShowDeleteZone(poc: PocDetail): boolean {
  return poc.mayAct && !poc.deletePending && poc.state !== "deleted";
}

export function DeleteZone({ poc, busy, onAct, deleting, setDeleting }: {
  poc: PocDetail; busy: boolean; onAct: RunAct; deleting: boolean; setDeleting: (open: boolean) => void;
}) {
  const t = useT();
  if (!mayShowDeleteZone(poc)) return null;
  if (deleting && poc.acts.delete) {
    return (
      <div className="poc-box poc-danger" data-testid="poc-detail-danger">
        <DeleteDialog name={poc.title || poc.name} busy={busy} onAct={onAct} onClose={() => setDeleting(false)} />
      </div>
    );
  }
  return (
    <section className="poc-box poc-danger" aria-labelledby="poc-danger-title" data-testid="poc-detail-danger">
      <h2 id="poc-danger-title">{t("pocs.detail.danger.title")}</h2>
      <p>{t("pocs.detail.danger.help")}</p>
      <button type="button" className="btn danger" disabled={busy || !poc.acts.delete} data-testid="poc-detail-act-delete"
        onClick={() => setDeleting(true)}>
        {t("pocs.detail.danger.open")}
      </button>
    </section>
  );
}

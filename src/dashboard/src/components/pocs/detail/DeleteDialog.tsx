"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import type { RunAct } from "./actRefusal";

// 2026-11-23-c81ed: deleting a PoC asks for its name first; the server checks the name it is sent against the PoC's.
// 2026-12-01-7adec: name is the TITLE the header shows (the key only for a PoC without one) — never the technical key.
// 2026-12-02-765fb: one dialog per act, each with its own confirmation — delete deletes the deployment, remove the PoC.
// 2026-12-02-7754: `waits` holds only the confirmation while another act or run is under way; Cancel stays.

export type DeleteAct = "delete" | "remove";

const WORDS: Record<DeleteAct, { title: TextKey; help: TextKey; confirm: TextKey }> = {
  delete: { title: "pocs.detail.delete.title", help: "pocs.detail.delete.help", confirm: "pocs.detail.delete.confirm" },
  remove: { title: "pocs.detail.remove.title", help: "pocs.detail.remove.help", confirm: "pocs.detail.remove.confirm" },
};

export function DeleteDialog({ act = "delete", name, busy, waits = false, onAct, onClose }: {
  act?: DeleteAct; name: string; busy: boolean; waits?: boolean; onAct: RunAct; onClose: () => void;
}) {
  const t = useT();
  const [typed, setTyped] = useState("");
  const id = `poc-${act}-name`;
  const words = WORDS[act];
  const submit = async () => {
    if (await onAct(act, { confirmName: typed })) onClose();
  };
  return (
    <section className="poc-box poc-delete" role="dialog" aria-modal="false" aria-labelledby={`poc-${act}-title`}
      data-testid="poc-detail-delete-dialog" data-act={act}>
      <h2 id={`poc-${act}-title`}>{t(words.title, { name })}</h2>
      <p>{t(words.help)}</p>
      <label className="poc-meta" htmlFor={id}>{t("pocs.detail.delete.label", { name })}</label>
      <div className="poc-field">
        <input id={id} type="text" className="mono" value={typed} spellCheck={false} autoComplete="off"
          data-testid="poc-detail-delete-name" onChange={(e) => setTyped(e.target.value)} />
      </div>
      <div className="poc-bar">
        <button type="button" className="btn danger" disabled={busy || waits || typed.trim() !== name.trim()} data-testid="poc-detail-delete-confirm"
          onClick={() => void submit()}>
          {t(words.confirm)}
        </button>
        <button type="button" className="btn" disabled={busy} data-testid="poc-detail-delete-cancel" onClick={onClose}>
          {t("pocs.detail.delete.cancel")}
        </button>
      </div>
    </section>
  );
}

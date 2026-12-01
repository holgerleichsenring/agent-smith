"use client";

import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import type { PocAct, PocDetail } from "@/lib/pocsApi";
import type { RunAct } from "./actRefusal";

// 2026-11-23-c81ed: Stop, Start and Apply — each enabled only when the server's answer admits it from the PoC's state
// for this caller. Each is a run that changes the desired state and commits it; Argo CD carries it out.
// Roll back sits on the revision it rolls back to.
// 2026-12-01-e317: "In the cluster" — each act with one line on what it does. Delete left for its own danger zone
// (DeleteZone).

const BUTTONS: { act: Exclude<PocAct, "rollback" | "delete">; label: TextKey; help: TextKey }[] = [
  { act: "stop", label: "pocs.detail.act.stop", help: "pocs.detail.act.stop.help" },
  { act: "start", label: "pocs.detail.act.start", help: "pocs.detail.act.start.help" },
  { act: "apply", label: "pocs.detail.act.apply", help: "pocs.detail.act.apply.help" },
];

export function ActButtons({ poc, busy, onAct }: { poc: PocDetail; busy: boolean; onAct: RunAct }) {
  const t = useT();
  return (
    <section className="poc-box poc-acts" data-testid="poc-detail-acts">
      <h2>{t("pocs.detail.acts.title")}</h2>
      <p className="poc-meta">{poc.mayAct ? t("pocs.detail.acts.note") : t("pocs.detail.acts.mayNot")}</p>
      <div className="poc-act-rows">
        {BUTTONS.map(({ act, label, help }) => (
          <div key={act} className="poc-act-row">
            <button type="button" className="btn" disabled={busy || !poc.acts[act]} data-testid={`poc-detail-act-${act}`}
              aria-describedby={`poc-act-help-${act}`} onClick={() => void onAct(act)}>
              {t(label)}
            </button>
            <span className="poc-meta" id={`poc-act-help-${act}`} data-testid={`poc-detail-act-${act}-help`}>{t(help)}</span>
          </div>
        ))}
      </div>
    </section>
  );
}

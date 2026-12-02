"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import { pocRolloutPagePath } from "@/lib/pocRevisionPath";
import type { PocRevisionRow } from "@/lib/pocsApi";

// 2026-12-02-d5ff: the running revision was committed, but Argo CD refused to show its rollout (401/403). That is a
// warning, not a failure: the app may well run. It says the two causes and their fixes, and whether the address answered;
// the Rollout page holds the step's own sentence. 2026-12-02-ceb4: liveUrl is set only when the address confirmed the app
// (a 404 does not), so "answered" here means the app answered.

export function ArgoRefusedNote({ pocId, revisions }: { pocId: number; revisions: PocRevisionRow[] }) {
  const t = useT();
  const current = revisions.find((row) => row.current);
  if (current?.rolloutState !== "refused") return null;
  return (
    <section className="poc-warning" role="status" data-testid="poc-detail-argo-refused">
      <strong>{t("pocs.detail.argoRefused.title")}</strong>{" "}
      {t(current.liveUrl ? "pocs.detail.argoRefused.answered" : "pocs.detail.argoRefused.unanswered")}{" "}
      {t("pocs.detail.argoRefused.fix")}
      {current.runId && (
        <>{" "}<Link href={pocRolloutPagePath(pocId, current.runId)} data-testid="poc-detail-argo-refused-steps">{t("pocs.failure.steps")} →</Link></>
      )}
    </section>
  );
}

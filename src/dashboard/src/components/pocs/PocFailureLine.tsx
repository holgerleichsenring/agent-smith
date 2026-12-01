"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import { pocRolloutPagePath } from "@/lib/pocRevisionPath";
import type { PocLastFailure } from "@/lib/pocsApi";

// 2026-12-01-b518b: a PoC's last run failed — its sentence, and for a poc-deploy the PoC's Rollout page, which shows that
// run's steps. Another act's run has no rollout of its own there, so it links nothing (the header's last-run link remains).

const DEPLOY_PIPELINE = "poc-deploy";

export function PocFailureLine({ pocId, failure, testId, alert = false }: {
  pocId: number; failure: PocLastFailure; testId: string; alert?: boolean;
}) {
  const t = useT();
  return (
    <div className="poc-failure" role={alert ? "alert" : undefined} data-testid={testId}>
      {failure.sentence ? t("pocs.failure.said", { sentence: failure.sentence }) : t("pocs.failure.silent")}
      {failure.pipeline === DEPLOY_PIPELINE && (
        <>{" "}<Link href={pocRolloutPagePath(pocId, failure.runId)} data-testid={`${testId}-steps`}>{t("pocs.failure.steps")} →</Link></>
      )}
    </div>
  );
}

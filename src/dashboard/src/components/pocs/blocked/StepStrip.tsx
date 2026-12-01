"use client";

import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import { blockingVerdict } from "@/lib/pocBlockingVerdict";
import { pocChain } from "@/lib/pocChain";
import type { PocRevisionView } from "@/lib/pocsApi";
import type { RunStepRow } from "@/lib/runStepsApi";
import { cn } from "@/lib/utils";

// 2026-11-23-933dc: the way a revision travels, as chips. 2026-12-01-7cfbc: the chips are the PoC chain's ten stages
// (lib/pocChain), read from the revision's run steps when they were read, so seal, the deployment commit, the rollout and
// live show their real state instead of a fixed pending deploy.

export function StepStrip({ view, steps }: { view: PocRevisionView; steps: RunStepRow[] | null }) {
  const t = useT();
  const blocks = blockingVerdict(view)?.blocks.length ?? 0;
  const stages = pocChain({ ...view, current: true }, steps, null);
  return (
    <ol className="poc-strip" aria-label={t("pocs.revision.steps")} data-testid="poc-revision-steps">
      {stages.map((stage) => (
        <li key={stage.id} className={cn("poc-chip", stage.look)} data-testid={`poc-step-${stage.id}`} data-look={stage.look}>
          {stage.look === "done" && <Mark path="M3 8.5l3 3 7-7" />}
          {stage.look === "bad" && <Mark path="M4 4l8 8M12 4l-8 8" />}
          {t(`pocs.story.stage.${stage.id}` as TextKey)}
          {stage.sentence === "pocs.story.blocked" && blocks > 0 && (
            <span> · {t("pocs.revision.step.blocks", { count: blocks })}</span>
          )}
          {stage.id === "codeScan" && view.state === "overruled" && <span> · {t("pocs.revision.step.overruled")}</span>}
          {stage.id === "sourceCommit" && view.commitSha && <span className="mono">{view.commitSha.slice(0, 7)}</span>}
          {stage.id === "push" && view.digest && <span className="mono" data-testid="poc-step-digest">{view.digest.slice(7, 19)}</span>}
        </li>
      ))}
    </ol>
  );
}

function Mark({ path }: { path: string }) {
  return (
    <svg width="13" height="13" viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth="2.4" aria-hidden="true">
      <path d={path} />
    </svg>
  );
}

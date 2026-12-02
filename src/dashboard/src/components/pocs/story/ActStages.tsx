"use client";

import type { ReactNode } from "react";
import { useT } from "@/hooks/useT";
import type { RunStepRow } from "@/lib/runStepsApi";
import { actSteps } from "../detail/actRunWords";
import { tookWords } from "./chainWords";
import { StageList } from "./StageList";

// 2026-12-02-d593: an act run (stop, start, apply, rollback, a delete) is not the ten-stage chain — its own steps, worded as
// the act card words them (actSteps), drawn as the revision's stepper: a running step says what it does, a failed one its
// message.

export function ActStages({ rows, testId, extras }: {
  rows: RunStepRow[];
  testId: string;
  /** What a page adds under a step, by its command ("GitOpsCommit") — `id` is the step row's test id. */
  extras?: (command: string, id: string) => ReactNode;
}) {
  const t = useT();
  return (
    <StageList testId={testId} label={t("pocs.revision.steps")} rows={actSteps(t, rows).map((step) => ({
      id: step.key,
      look: step.look,
      label: step.label,
      time: step.look === "pending" || step.look === "running" ? "" : tookWords(t, step.seconds),
      line: step.line,
      extra: extras?.(step.command, `${testId}-${step.key}`),
    }))} />
  );
}

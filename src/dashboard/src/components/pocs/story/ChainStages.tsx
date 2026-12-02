"use client";

import Link from "next/link";
import type { ReactNode } from "react";
import { useDateLocale, useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import type { ChainStage, ChainStageId } from "@/lib/pocChain";
import { atWords, tookWords } from "./chainWords";
import { StageList } from "./StageList";

// 2026-12-01-7cfbc: one revision's stages top to bottom — a mark, the stage, its time and the one sentence that matters.
// A block links where it says why; the live stage links the address. 2026-12-02-d593: back from 9da00138c^ as the one
// stepper of a revision, on its page and on its run's Rollout page; a page may put more under a stage (extras).

export function ChainStages({ stages, whyHref, testId, extras }: {
  stages: ChainStage[];
  /** Where a blocked stage's See why leads. */
  whyHref: (stage: ChainStageId) => string;
  testId: string;
  /** What a page adds under a stage — `id` is the stage row's test id. */
  extras?: (stage: ChainStageId, id: string) => ReactNode;
}) {
  const t = useT();
  const locale = useDateLocale();
  return (
    <StageList testId={testId} label={t("pocs.revision.steps")} rows={stages.map((stage) => {
      const id = `${testId}-${stage.id}`;
      return {
        id: stage.id,
        look: stage.look,
        label: stage.url
          ? <a href={stage.url} target="_blank" rel="noreferrer" data-testid={`${id}-url`}>{stage.url} ↗</a>
          : t(`pocs.story.stage.${stage.id}` as TextKey),
        time: stage.look === "pending" ? "" : tookWords(t, stage.seconds) || atWords(stage.at, locale),
        line: (
          <>
            {t(stage.sentence, stage.values)}
            {stage.message && <> {stage.message}</>}
            {stage.sentence === "pocs.story.blocked" && (
              <> <Link href={whyHref(stage.id)} data-testid={`${id}-why`}>{t("pocs.story.seeWhy")} →</Link></>
            )}
          </>
        ),
        extra: extras?.(stage.id, id),
      };
    })} />
  );
}

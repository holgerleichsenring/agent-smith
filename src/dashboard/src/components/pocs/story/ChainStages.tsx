"use client";

import Link from "next/link";
import { useDateLocale, useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import type { ChainStage } from "@/lib/pocChain";
import { atWords, tookWords } from "./chainWords";

// 2026-12-01-7cfbc: one revision's stages top to bottom — a mark, the stage, its time and the one sentence that matters.
// A block links the revision page that says why; the live stage links the address.

// 2026-12-02-d5ff: a note (not followed) and a warning (Argo CD refused) have marks of their own.
const MARKS: Partial<Record<ChainStage["look"], string>> = { done: "✓", bad: "✕", warn: "!", note: "–" };

export function ChainStages({ stages, whyHref, testId }: { stages: ChainStage[]; whyHref: string; testId: string }) {
  const t = useT();
  const locale = useDateLocale();
  return (
    <ol className="poc-chain" data-testid={testId}>
      {stages.map((stage) => {
        const id = `${testId}-${stage.id}`;
        const time = stage.look === "pending" ? "" : tookWords(t, stage.seconds) || atWords(stage.at, locale);
        return (
          <li key={stage.id} className={`poc-stage ${stage.look}`} data-testid={id} data-look={stage.look}>
            <span className="poc-stage-mark" aria-hidden="true">{MARKS[stage.look] ?? ""}</span>
            <span className="poc-stage-label">
              {stage.url
                ? <a href={stage.url} target="_blank" rel="noreferrer" data-testid={`${id}-url`}>{stage.url} ↗</a>
                : t(`pocs.story.stage.${stage.id}` as TextKey)}
            </span>
            <span className="poc-stage-time">{time}</span>
            <span className="poc-stage-line">
              {t(stage.sentence, stage.values)}
              {stage.message && <> {stage.message}</>}
              {stage.sentence === "pocs.story.blocked" && (
                <> <Link href={whyHref} data-testid={`${id}-why`}>{t("pocs.story.seeWhy")} →</Link></>
              )}
            </span>
          </li>
        );
      })}
    </ol>
  );
}

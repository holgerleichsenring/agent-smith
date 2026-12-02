"use client";

import Link from "next/link";
import type { ReactNode } from "react";
import { useDateLocale, useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import { pocChain, type ChainRevision, type ChainStageId } from "@/lib/pocChain";
import { scanMark } from "@/lib/pocScans";
import { pocRevisionPagePath, pocRolloutPagePath } from "@/lib/pocRevisionPath";
import type { RunStepRow } from "@/lib/runStepsApi";
import { ChainStages } from "./ChainStages";
import { atWords, gistOf } from "./chainWords";

// 2026-12-01-7cfbc: one revision's story — its number, where it got to in one word, when it was uploaded, a bar of its ten
// stages, and the stages themselves. 2026-12-02-d593: back from 9da00138c^ at the top of the revision's page and of its
// run's Rollout page, always open; Roll back and Retry stay on the Deployments table. Each page leaves out what it says
// itself: the revision page its number, scan marks and Details; the Rollout page its Rollout link.

const ROLLOUT_STATES: Record<string, TextKey> = {
  healthy: "pocs.rollout.state.healthy",
  failed: "pocs.rollout.state.failed",
  unfollowed: "pocs.rollout.state.unfollowed", // 2026-12-02-d5ff
  refused: "pocs.rollout.state.refused",
};

export type StoryRevision = ChainRevision & { number: number; runId: string | null };

export interface RevisionStoryProps {
  pocId: number;
  revision: StoryRevision;
  steps: RunStepRow[] | null;
  /** The PoC's link; the Live stage shows it for the revision the PoC runs. */
  url: string | null;
  /** The revision's run is under way: the page re-reads it every few seconds. */
  live: boolean;
  /** The page the story sits on. */
  on: "revision" | "rollout";
  /** Where a blocked stage's See why leads. */
  whyHref: (stage: ChainStageId) => string;
  testId: string;
  chainTestId: string;
  extras?: (stage: ChainStageId, id: string) => ReactNode;
}

export function RevisionStory({ pocId, revision, steps, url, live, on, whyHref, testId, chainTestId, extras }: RevisionStoryProps) {
  const t = useT();
  const locale = useDateLocale();
  const stages = pocChain(revision, steps, url);
  const gist = gistOf(t, stages, live);
  const rollout = revision.rolloutState ? ROLLOUT_STATES[revision.rolloutState] : undefined;
  return (
    <section className="poc-rev open" data-testid={testId} data-current={revision.current ? "true" : undefined}
      aria-label={t("pocs.story.revision", { revision: revision.number })}>
      <div className="poc-rev-head">
        {on === "rollout" && <span className="poc-rev-n">{t("pocs.story.revision", { revision: revision.number })}</span>}
        <span className={`poc-badge ${gist.tone}`} data-testid={`${testId}-gist`}><span className="poc-badge-dot" aria-hidden="true" />{gist.text}</span>
        {revision.uploadedAt && <span className="poc-meta">{t("pocs.story.uploaded", { at: atWords(revision.uploadedAt, locale) })}</span>}
        <span className="poc-mini" aria-hidden="true">{stages.map((stage) => <b key={stage.id} className={stage.look} />)}</span>
        {revision.current && <span className="poc-current" data-testid={`${testId}-current`}>{t("pocs.detail.revisions.current")}</span>}
        {rollout && <span className="poc-meta" data-testid={`${testId}-rollout`}>{t(rollout)}</span>}
        {/* 2026-12-02-765fe: the two scans as small marks; the revision page has a section for each. */}
        {on === "rollout" && revision.scans && (
          <span className="poc-meta poc-scan-marks" data-testid={`${testId}-scans`}>
            {scanMark(t, "code", revision.scans.code)} · {scanMark(t, "image", revision.scans.image)}
          </span>
        )}
        <span className="poc-row-acts">
          {on === "rollout" && (
            <Link href={pocRevisionPagePath(pocId, revision.number)} data-testid={`${testId}-page`}>{t("pocs.story.details")}</Link>
          )}
          {on === "revision" && revision.runId && (
            <Link href={pocRolloutPagePath(pocId, revision.runId)} data-testid={`${testId}-rollout-link`}>{t("pocs.rollout.title")} →</Link>
          )}
        </span>
      </div>
      {live && <p className="poc-meta poc-rev-live" data-testid={`${testId}-live`}>{t("pocs.story.live")}</p>}
      <ChainStages stages={stages} whyHref={whyHref} testId={chainTestId} extras={extras} />
    </section>
  );
}

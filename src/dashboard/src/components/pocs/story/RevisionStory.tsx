"use client";

import Link from "next/link";
import { useDateLocale, useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import { pocChain } from "@/lib/pocChain";
import { scanMark } from "@/lib/pocScans";
import { pocRevisionPagePath, pocRolloutPagePath } from "@/lib/pocRevisionPath";
import type { PocRevisionRow } from "@/lib/pocsApi";
import type { RunStepRow } from "@/lib/runStepsApi";
import { cn } from "@/lib/utils";
import type { RunAct } from "../detail/actRefusal";
import { ChainStages } from "./ChainStages";
import { atWords, gistOf } from "./chainWords";

// 2026-12-01-7cfbc: one revision of a PoC's story — its number, where it got to in one word, when it was uploaded, a bar of
// its ten stages, Roll back where the server allows it, its revision and Rollout pages; opened, the stages themselves.
// The test ids are those of the revisions table it replaces (2026-11-23-c81ed).

const ROLLOUT_STATES: Record<string, TextKey> = {
  healthy: "pocs.rollout.state.healthy",
  failed: "pocs.rollout.state.failed",
  unfollowed: "pocs.rollout.state.unfollowed", // 2026-12-02-d5ff
  refused: "pocs.rollout.state.refused",
};

export interface RevisionStoryProps {
  pocId: number;
  row: PocRevisionRow;
  steps: RunStepRow[] | null;
  url: string | null;
  /** The PoC's run is under way and this is its newest revision. */
  live: boolean;
  open: boolean;
  onToggle: () => void;
  mayRollBack: boolean;
  busy: boolean;
  onAct: RunAct;
  /** 2026-12-01-7adeb: present when the server offers Retry for this revision. */
  onRetry?: () => void;
}

export function RevisionStory({ pocId, row, steps, url, live, open, onToggle, mayRollBack, busy, onAct, onRetry }: RevisionStoryProps) {
  const t = useT();
  const locale = useDateLocale();
  const stages = pocChain(row, steps, url);
  const gist = gistOf(t, stages, live);
  const id = `poc-detail-revision-${row.number}`;
  const rollout = row.rolloutState ? ROLLOUT_STATES[row.rolloutState] : undefined;
  return (
    <article className={cn("poc-rev", open && "open")} data-testid={id} data-current={row.current ? "true" : undefined}>
      <div className="poc-rev-head">
        <button type="button" className="poc-rev-toggle" aria-expanded={open} onClick={onToggle} data-testid={`${id}-toggle`}>
          <span className="poc-rev-n">{t("pocs.story.revision", { revision: row.number })}</span>
          <span className={`poc-badge ${gist.tone}`} data-testid={`${id}-gist`}><span className="poc-badge-dot" aria-hidden="true" />{gist.text}</span>
          {row.uploadedAt && <span className="poc-meta">{t("pocs.story.uploaded", { at: atWords(row.uploadedAt, locale) })}</span>}
          <span className="poc-mini" aria-hidden="true">{stages.map((stage) => <b key={stage.id} className={stage.look} />)}</span>
        </button>
        {row.current && <span className="poc-current" data-testid={`${id}-current`}>{t("pocs.detail.revisions.current")}</span>}
        {rollout && <span className="poc-meta" data-testid={`${id}-rollout`}>{t(rollout)}</span>}
        {/* 2026-12-02-765fe: the two scans as small marks. */}
        {row.scans && (
          <span className="poc-meta poc-scan-marks" data-testid={`${id}-scans`}>
            {scanMark(t, "code", row.scans.code)} · {scanMark(t, "image", row.scans.image)}
          </span>
        )}
        <span className="poc-row-acts">
          <Link href={pocRevisionPagePath(pocId, row.number)} data-testid={`${id}-page`}>{t("pocs.story.details")}</Link>
          {row.runId && (
            <Link href={pocRolloutPagePath(pocId, row.runId)} data-testid={`${id}-rollout-link`}>{t("pocs.rollout.title")} →</Link>
          )}
          {row.mayRollBack && mayRollBack && (
            <button type="button" className="btn" disabled={busy} data-testid={`${id}-rollback`}
              onClick={() => void onAct("rollback", { revision: row.number })}>
              {t("pocs.detail.act.rollback")}
            </button>
          )}
          {onRetry && (
            <button type="button" className="btn" disabled={busy} data-testid={`${id}-retry`} onClick={onRetry}>
              {t("pocs.retry")}
            </button>
          )}
        </span>
      </div>
      {open && <ChainStages stages={stages} whyHref={pocRevisionPagePath(pocId, row.number)} testId={`${id}-chain`} />}
    </article>
  );
}

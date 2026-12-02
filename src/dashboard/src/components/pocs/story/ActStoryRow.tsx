"use client";

import Link from "next/link";
import { useDateLocale, useT } from "@/hooks/useT";
import { pocRolloutPagePath } from "@/lib/pocRevisionPath";
import type { PocActRun } from "@/lib/pocsApi";
import { ACT_LABEL, actHead, secondsBetween } from "../detail/actRunWords";
import { atWords, tookWords, type GistTone } from "./chainWords";

// 2026-12-02-8d8d: one act run in the PoC's story, beside the revisions — the act, how it came out, who started it and
// when, how long it took (so far), and its Rollout page.

const TONES: Record<PocActRun["outcome"], GistTone> = { running: "run", done: "ok", failed: "bad" };

export function ActStoryRow({ pocId, run }: { pocId: number; run: PocActRun }) {
  const t = useT();
  const locale = useDateLocale();
  const id = `poc-story-act-${run.runId}`;
  const outcome = run.outcome === "running" ? t("pocs.story.act.running")
    : run.outcome === "failed" ? t("pocs.story.act.failed") : actHead(t, run.act, "done", run.expiry);
  const at = atWords(run.startedAt, locale);
  const by = run.actor ? t("pocs.story.act.by", { who: run.byYou ? t("pocs.story.act.you") : run.actor, at }) : at;
  return (
    <article className="poc-act-entry" data-testid={id} data-outcome={run.outcome}>
      <span className={`poc-badge ${TONES[run.outcome]}`}><span className="poc-badge-dot" aria-hidden="true" />{t(ACT_LABEL[run.act])}</span>
      <span className="poc-act-entry-what">
        <span data-testid={`${id}-outcome`}>{outcome}</span> <span className="poc-meta">· {by}</span>
      </span>
      <span className="poc-stage-time" data-testid={`${id}-took`}>
        {tookWords(t, Math.max(1, secondsBetween(run.startedAt, run.finishedAt, Date.now())))}
      </span>
      <Link href={pocRolloutPagePath(pocId, run.runId)} data-testid={`${id}-run`}>{t("pocs.rollout.title")} →</Link>
    </article>
  );
}

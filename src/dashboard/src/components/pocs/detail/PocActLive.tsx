"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { relativeAgo } from "@/components/jobs/RunStats";
import { useDateLocale, useT } from "@/hooks/useT";
import { pocRolloutPagePath, pocTabPath } from "@/lib/pocRevisionPath";
import type { PocAct, PocClusterAct } from "@/lib/pocsApi";
import { fetchRunSteps, type RunStepRow } from "@/lib/runStepsApi";
import { cn } from "@/lib/utils";
import { tookWords } from "../story/chainWords";
import { actHead, actSteps, secondsBetween } from "./actRunWords";
import type { ActCard } from "./useActProgress";

// 2026-12-02-8d8d: the act's run at the top of the cluster card — while it runs a small live story (headline, how long
// since it started, a bar of its steps, each finished step's time and the running step's sentence); once done and watched
// here "Applied · took 48 s · 10:53" with every step green, then after ACT_DONE_SHOWN_MS one line "Applied 2m ago" (on a
// page load that line at once); failed and still the PoC's last run, it stays open in red with the reason and Retry.

/** How long a finished act the page watched stays open before it folds to one line: long enough to read the outcome. */
export const ACT_DONE_SHOWN_MS = 30_000;

const TICK_MS = 1_000;

export function PocActLive({ pocId, card, version, blocked, acts, onRetry, show }: {
  pocId: number; card: ActCard;
  /** 2026-12-02-765fd: only the open card (under the header) or only the folded line (the Running tab's last act); both
   *  when unset. */
  show?: "open" | "folded";
  /** What the server admits from the PoC's state; Retry follows it. */
  acts: Record<PocAct, boolean>;
  /** Changes with every page read; while the run is under way each one reads its steps again. */
  version: unknown;
  /** Retry waits while another run is live or a click is on its way. */
  blocked: boolean;
  onRetry: (act: PocClusterAct) => void;
}) {
  const t = useT();
  const locale = useDateLocale();
  const run = card.kind === "run" ? card.run : null;
  const outcome = run?.outcome ?? "running";
  const finishedMs = run?.finishedAt ? new Date(run.finishedAt).getTime() : null;
  const watched = card.kind === "run" && card.watched && finishedMs !== null;
  // The folded line ticks only to appear when a watched act's moment is over; while the act runs it is hidden.
  const doneWindow = watched && Date.now() - finishedMs! < ACT_DONE_SHOWN_MS;
  const now = useNow(show === "folded" ? doneWindow : outcome === "running" || doneWindow);
  const open = !run || outcome === "running" || (outcome === "failed" && card.kind === "run" && card.last)
    || (outcome === "done" && watched && now - finishedMs! < ACT_DONE_SHOWN_MS);
  const rows = useActSteps(pocId, open && show !== "folded" ? run?.runId ?? null : null, outcome, version);
  const act = card.kind === "run" ? card.run.act : card.act;
  const head = actHead(t, act, outcome, run?.expiry);
  const runLink = run && (
    <Link href={pocRolloutPagePath(pocId, run.runId)} data-testid="poc-act-live-run">{t("pocs.rollout.title")} →</Link>
  );
  if (show === (open ? "folded" : "open")) return null;
  if (!open && run) {
    return (
      <p className="poc-meta poc-act-line" data-testid="poc-act-line" data-outcome={outcome}>
        {t("pocs.act.line", { what: head, ago: relativeAgo(t, run.finishedAt ?? run.startedAt, now) })} · {runLink}
      </p>
    );
  }
  const steps = rows ? actSteps(t, rows) : [];
  const startedAt = card.kind === "run" ? card.run.startedAt : card.startedAt;
  const meta = card.kind === "pending" ? t("pocs.act.starting")
    : outcome === "running" ? t("pocs.act.startedAgo", { took: tookWords(t, Math.max(1, secondsBetween(startedAt, null, now))) })
    : t("pocs.act.took", {
      took: tookWords(t, Math.max(1, secondsBetween(startedAt, run!.finishedAt, now))),
      at: new Date(run!.finishedAt ?? startedAt).toLocaleTimeString(locale, { timeStyle: "short" }),
    });
  return (
    <div id="poc-act-live" className={cn("poc-act-live", outcome)} data-testid="poc-act-live" data-outcome={card.kind === "pending" ? "pending" : outcome}
      role={outcome === "failed" ? "alert" : "status"}>
      <div className="poc-act-live-head">
        <b data-testid="poc-act-live-head">{head}</b>
        <span className="poc-meta" data-testid="poc-act-live-meta">{meta}</span>
      </div>
      {steps.length > 0 && (
        <>
          <div className="poc-act-bar" aria-hidden="true">{steps.map((step) => <i key={step.key} className={step.look} />)}</div>
          <ol className="poc-act-steps" data-testid="poc-act-live-steps">
            {steps.map((step) => (
              <li key={step.key} className={step.look} data-look={step.look} data-testid={`poc-act-step-${step.key}`}>
                <i className="poc-act-dot" aria-hidden="true" />
                <span className="poc-act-step-label">{step.label}</span>
                <span className="poc-act-step-time">{step.look === "running" ? step.line : tookWords(t, step.seconds)}</span>
                {step.look === "bad" && step.line && <span className="poc-act-step-line">{step.line}</span>}
              </li>
            ))}
          </ol>
        </>
      )}
      {run && outcome === "failed" && (
        <p className="poc-act-reason" data-testid="poc-act-live-reason">{run.reason ?? t("pocs.act.noReason")}</p>
      )}
      <div className="poc-act-live-foot">
        {runLink}
        {/* A rollback names its revision, a deployment's delete its title: neither is posted again from here.
            2026-12-02-7754: a failed Delete PoC opens its confirmation in the danger zone (onRetry), which asks for the title again. */}
        {run && outcome === "failed" && run.act === "remove" ? (blocked || !acts.remove
          ? <button type="button" className="btn" disabled data-testid="poc-act-live-retry-remove">{t("pocs.act.retryRemove")}</button>
          : (
            <Link href={`${pocTabPath(pocId, "settings")}#poc-settings-danger`} className="btn" data-testid="poc-act-live-retry-remove"
              onClick={() => onRetry("remove")}>
              {t("pocs.act.retryRemove")}
            </Link>
          )) : run && outcome === "failed" && (run.act === "rollback" || run.act === "delete"
          ? <span className="poc-meta">{t(run.act === "rollback" ? "pocs.act.retryRollback" : "pocs.act.retryDelete")}</span>
          : (
            <button type="button" className="btn" disabled={blocked || !acts[run.act]} data-testid="poc-act-live-retry" onClick={() => onRetry(run.act)}>
              {t("pocs.retry")}
            </button>
          ))}
      </div>
    </div>
  );
}

/** The clock, ticking each second while `active`. */
function useNow(active: boolean): number {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!active) return;
    const timer = setInterval(() => setNow(Date.now()), TICK_MS);
    return () => clearInterval(timer);
  }, [active]);
  return active ? now : Date.now();
}

/** The act run's steps: read once, again on every page read while it runs, and once more when its outcome changes. */
function useActSteps(pocId: number, runId: string | null, outcome: string, version: unknown): RunStepRow[] | null {
  const [rows, setRows] = useState<RunStepRow[] | null>(null);
  const tick = outcome === "running" ? version : null;
  useEffect(() => {
    if (!runId) return;
    const abort = new AbortController();
    fetchRunSteps(runId, abort.signal, pocId).then(setRows).catch(() => {
      // A failed read keeps the steps of the last one; the next page read asks again.
    });
    return () => abort.abort();
  }, [pocId, runId, outcome, tick]);
  return rows;
}

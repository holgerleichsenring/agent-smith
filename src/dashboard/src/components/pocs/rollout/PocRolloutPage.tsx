"use client";

import Link from "next/link";
import { useEffect, useState, type ReactNode } from "react";
import { commandKey, stepState } from "@/components/jobs/runlog/runSections";
import { stepDetailLines } from "@/components/jobs/runlog/stepDetailLines";
import { useRunStepEvents } from "@/hooks/useRunStepEvents";
import { useDateLocale, useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import { pocRevisionPagePath } from "@/lib/pocRevisionPath";
import { getPocRevision, getPocRollout, type PocRevisionView, type PocRolloutView } from "@/lib/pocsApi";
import { runPath } from "@/lib/runPath";
import { useShellScope } from "@/hooks/useShellScope";
import { fetchRunSteps, type RunStepRow } from "@/lib/runStepsApi";
import type { ChainStageId } from "@/lib/pocChain";
import { ActStages } from "../story/ActStages";
import { RevisionStory } from "../story/RevisionStory";
import "@/styles/pocs.css";

// 2026-11-23-c81ec: /pocs/{pocId}/rollouts/{runId} — the run that deploys a PoC, step by step, with the rollout's live
// lines (one per Argo CD reading). The PoC's address shows once the rollout settled healthy. The page re-reads while the
// run is live and stops once it has ended.
// 2026-12-01-7cfbb: the run page, the pipeline and the GitOps commit are linked only for a caller the whole shell is for.
// 2026-12-02-d593: the steps are the vertical stepper of the revision's page (RevisionStory) instead of a box per step;
// an act run (stop, start, apply, rollback, a delete) is its own steps drawn the same way (ActStages). Under their stages:
// the pipeline link, the GitOps commit and the Argo CD readings.

const POCS_LIST_PATH = "/pocs";

/** How often the page re-reads the rollout, the steps and the revision while the run is live. */
export const ROLLOUT_POLL_INTERVAL_MS = 3000;

/** The commands whose stages carry the page's extras, by chain stage. */
const STAGE_COMMANDS: Partial<Record<ChainStageId, string>> = {
  build: "PocPipelineBuild", gitops: "GitOpsCommit", rollout: "PocRolloutFollow",
};

type Load =
  | { status: "loading" }
  | { status: "missing" }
  | { status: "failed"; message: string }
  | { status: "ok"; view: PocRolloutView; steps: RunStepRow[] | null; revision: PocRevisionView | null };

/** The pipeline that takes a revision its way; every other PoC pipeline is an act's (stop, start, apply, a delete). */
const DEPLOY_PIPELINE = "poc-deploy";

/** 2026-12-02-d593: the server names the run's pipeline; a run it knows no row of reads as a revision's way. */
export function isActRun(view: PocRolloutView): boolean {
  return !!view.pipeline && view.pipeline !== DEPLOY_PIPELINE;
}

/** The run has ended once a revision's rollout settled, a step failed, or every step was reached and none is running.
 *  2026-12-02-d593: an act run's answer carries the PoC's current revision, whose rollout settled long ago — its steps
 *  decide alone, and a queued run (no steps yet) has not ended. */
export function rolloutEnded(view: PocRolloutView, steps: RunStepRow[] | null): boolean {
  if (view.rolloutState !== null && !isActRun(view)) return true;
  const rows = steps ?? [];
  if (rows.some((s) => stepState(s) === "bad")) return true;
  return rows.length > 0 && rows.every((s) => !s.planned && !!s.status && s.status !== "running");
}

export function PocRolloutPage({ pocId, runId }: { pocId: number; runId: string }) {
  const t = useT();
  const [load, setLoad] = useState<Load>({ status: "loading" });
  const valid = Number.isInteger(pocId) && pocId > 0 && runId.length > 0;

  useEffect(() => {
    if (!valid) return;
    const abort = new AbortController();
    let timer: ReturnType<typeof setTimeout> | undefined;
    const read = async () => {
      try {
        const view = await getPocRollout(pocId, runId, abort.signal);
        if (abort.signal.aborted) return;
        if (!view) {
          setLoad({ status: "missing" });
          return;
        }
        const [steps, revision] = await Promise.all([
          // 2026-12-01-9351b: through the PoC. 2026-12-02-d593: a failed read is null — the revision decides its stages.
          fetchRunSteps(runId, abort.signal, pocId).catch(() => null),
          view.revision !== null ? getPocRevision(pocId, view.revision, abort.signal).catch(() => null) : Promise.resolve(null),
        ]);
        if (abort.signal.aborted) return;
        setLoad({ status: "ok", view, steps, revision });
        if (!rolloutEnded(view, steps)) timer = setTimeout(() => void read(), ROLLOUT_POLL_INTERVAL_MS);
      } catch (err: unknown) {
        if (abort.signal.aborted) return;
        setLoad({ status: "failed", message: err instanceof Error ? err.message : String(err) });
      }
    };
    void read();
    return () => {
      abort.abort();
      if (timer) clearTimeout(timer);
    };
  }, [pocId, runId, valid]);

  if (load.status === "ok") return <PocRolloutDetail view={load.view} steps={load.steps} revision={load.revision} />;
  const sentence = !valid || load.status === "missing" ? t("pocs.rollout.notFound")
    : load.status === "failed" ? t("pocs.rollout.failed", { message: load.message })
    : t("pocs.rollout.loading");
  return (
    <>
      <div className="poc-crumb"><Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link></div>
      <div className="msub note" data-testid={`poc-rollout-${!valid ? "missing" : load.status}`}>{sentence}</div>
    </>
  );
}

export function PocRolloutDetail({ view, steps, revision }: {
  view: PocRolloutView; steps: RunStepRow[] | null; revision: PocRevisionView | null;
}) {
  const t = useT();
  const full = useShellScope() === "full";
  const live = !rolloutEnded(view, steps);
  const act = isActRun(view);
  const rows = steps ?? [];
  const failed = (!act && view.rolloutState === "failed") || rows.some((s) => stepState(s) === "bad");
  // 2026-12-02-d593: an act's run reads the PoC's current revision, whose settled state is not the act's news while it
  // runs or after it failed.
  const quiet = act && (live || failed);
  const settled = !quiet && view.rolloutState === "healthy";
  // 2026-12-02-d5ff: committed without Argo CD following it — neutral when not connected, a warning when refused.
  const unfollowed = !quiet && (view.rolloutState === "unfollowed" || view.rolloutState === "refused");
  const badge = settled ? "ok" : failed ? "bad" : unfollowed && view.rolloutState === "unfollowed" ? "idle" : "run";
  const stateKey: TextKey = settled ? "pocs.rollout.state.healthy" : failed ? "pocs.rollout.state.failed"
    : unfollowed ? `pocs.rollout.state.${view.rolloutState as "unfollowed" | "refused"}` : "pocs.rollout.state.following";

  /** What goes under a stage, by the command that runs it. */
  const extra = (command: string | undefined, id: string): ReactNode => {
    if (command === "PocPipelineBuild" && full && view.pipelineUrl)
      return <a href={view.pipelineUrl} target="_blank" rel="noreferrer" data-testid={`${id}-pipeline`}>{t("pocs.revision.pipeline")} ↗</a>;
    if (command === "GitOpsCommit" && view.gitopsCommitSha) return full && view.gitopsCommitUrl
      ? <a href={view.gitopsCommitUrl} target="_blank" rel="noreferrer" className="mono" data-testid={`${id}-commit`}>{view.gitopsCommitSha.slice(0, 7)} ↗</a>
      : <span className="mono" data-testid={`${id}-commit`}>{view.gitopsCommitSha.slice(0, 7)}</span>;
    const row = command === "PocRolloutFollow" ? rows.find((s) => commandKey(s) === command) : undefined;
    // Keyed by status too: a step that ends is read again whole, so its last lines are not lost between polls.
    return row && <RolloutLines key={`${row.stepIndex}:${row.status ?? "planned"}`} view={view} row={row} live={live} testId={`${id}-lines`} />;
  };

  return (
    <div data-testid="poc-rollout" data-rollout={view.rolloutState ?? "following"}>
      <div className="poc-crumb">
        <Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link> / {view.title ?? view.name} / {t("pocs.rollout.title")}
      </div>
      <div className="m-head">
        <div>
          <h1 className="poc-rev-title">
            {t("pocs.rollout.title")}
            <span className={`poc-badge ${badge}`} data-testid="poc-rollout-state">
              <span className="poc-badge-dot" aria-hidden="true" />{t(stateKey)}
            </span>
          </h1>
          <div className="msub" data-testid="poc-rollout-sub">
            {settled && view.url ? (
              <>{t("pocs.rollout.sub.healthy")}{" "}
                <a href={view.url} target="_blank" rel="noreferrer" data-testid="poc-rollout-url">{view.url} ↗</a></>
            ) : failed ? t("pocs.rollout.sub.failed")
              : unfollowed ? <>{t(`pocs.rollout.sub.${view.rolloutState as "unfollowed" | "refused"}`)}{view.url && (
                <>{" "}<a href={view.url} target="_blank" rel="noreferrer" data-testid="poc-rollout-url">{view.url} ↗</a></>
              )}</>
              : t("pocs.rollout.sub.following")}
          </div>
          <div className="poc-meta">
            {view.revision !== null && (
              <Link href={pocRevisionPagePath(view.pocId, view.revision)} data-testid="poc-rollout-revision">
                {t("pocs.rollout.revision", { revision: view.revision })}
              </Link>
            )}{" "}
            {full && <Link href={runPath(view.runId)} data-testid="poc-rollout-run">{t("pocs.revision.run")} →</Link>}
          </div>
        </div>
      </div>
      {!act && revision ? (
        <RevisionStory pocId={view.pocId} revision={{ ...revision, number: revision.revision }} steps={steps}
          url={revision.url ?? view.url} live={live} on="rollout" whyHref={() => pocRevisionPagePath(view.pocId, revision.revision)}
          testId="poc-rollout-story" chainTestId="poc-rollout-chain" extras={(stage, id) => extra(STAGE_COMMANDS[stage], id)} />
      ) : rows.length > 0 ? (
        // An act's run — or a revision's run whose revision could not be read: its own steps, as they are.
        <ActStages rows={rows} testId="poc-rollout-act" extras={extra} />
      ) : (
        <p className="poc-meta" data-testid="poc-rollout-waiting">{t("pocs.rollout.waiting")}</p>
      )}
    </div>
  );
}

/** The live lines of one step, oldest first: for the rollout follow, one per Argo CD reading. */
function RolloutLines({ view, row, live, testId }: { view: PocRolloutView; row: RunStepRow; live: boolean; testId: string }) {
  const t = useT();
  const locale = useDateLocale();
  const reached = !row.planned && !!row.status;
  const { events } = useRunStepEvents(view.runId, reached ? row.stepIndex : null, live && row.status === "running", view.pocId);
  // stepDetailLines sorts newest first; a rollout reads top to bottom, oldest first.
  const lines = stepDetailLines(t, locale, events, !live).lines.slice().reverse();
  if (lines.length === 0) return null;
  return (
    <ul className="poc-rollout-lines" data-testid={testId}>
      {lines.map((line) => (
        <li key={line.key} className={`tone-${line.tone}`}>
          {line.at && <span className="mono poc-meta">{line.at}</span>} {line.text}
        </li>
      ))}
    </ul>
  );
}

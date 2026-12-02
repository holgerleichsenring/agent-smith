"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useT } from "@/hooks/useT";
import type { T } from "@/lib/i18n/translate";
import { pocNewVersionPath, pocRevisionPagePath } from "@/lib/pocRevisionPath";
import { blockingVerdict } from "@/lib/pocBlockingVerdict";
import { getPocRevision, type PocRevisionView } from "@/lib/pocsApi";
import { fetchRunSteps, type RunStepRow } from "@/lib/runStepsApi";
import { ROLLOUT_POLL_INTERVAL_MS } from "../rollout/PocRolloutPage";
import { runPath } from "@/lib/runPath";
import { useShellScope } from "@/hooks/useShellScope";
import { AuditList } from "../detail/AuditList";
import { AgentExplanation } from "./AgentExplanation";
import { OverruleBox } from "./OverruleBox";
import { ScanSection } from "./ScanSection";
import type { PocScanFacts } from "@/lib/pocScans";
import { RevisionStory } from "../story/RevisionStory";
import "@/styles/pocs.css";

// 2026-11-23-933dc: /pocs/{pocId}/revisions/{n} — why a revision is blocked, or what its scan noted and where it was
// committed. The overrule box is there only when the server says the caller may overrule; otherwise its sentence why not.
// 2026-12-01-7cfbb: the run and pipeline links only for a caller the whole shell is for.
// 2026-12-01-7cfbc: the strip reads the revision's run steps, and the page re-reads both while the server names a run of
// the PoC under way (liveRunId); it stops once none is.
// 2026-12-02-29a3b: a row of the PoC's Deployments opens this page; it lists the audit entries recorded with the revision.
// 2026-12-02-d593: the revision's way is the vertical stepper again (RevisionStory), at the top, instead of the chips.

const POCS_LIST_PATH = "/pocs";

// 2026-12-02-765fe: an answer without scan facts (a server before them) says nothing about either scan.
const UNKNOWN: PocScanFacts["code"] = { status: "not-run", at: null, seconds: null, blocks: 0, notes: 0, lifted: 0 };
const UNKNOWN_SCANS: PocScanFacts = { code: UNKNOWN, image: UNKNOWN };

type Load =
  | { status: "loading" } | { status: "missing" } | { status: "failed"; message: string }
  | { status: "ok"; view: PocRevisionView; steps: RunStepRow[] | null };

/** The revision and its run's steps; a failed steps read is null, and the revision decides its stages. */
async function readRevision(pocId: number, revision: number, signal: AbortSignal): Promise<Load> {
  const view = await getPocRevision(pocId, revision, signal);
  if (!view) return { status: "missing" };
  const steps = view.runId ? await fetchRunSteps(view.runId, signal, pocId).catch(() => null) : null; // 9351b: through the PoC
  return { status: "ok", view, steps };
}

export function PocRevisionPage({ pocId, revision }: { pocId: number; revision: number }) {
  const t = useT();
  const [load, setLoad] = useState<Load>({ status: "loading" });
  const valid = Number.isInteger(pocId) && Number.isInteger(revision) && pocId > 0 && revision > 0;

  useEffect(() => {
    if (!valid) return;
    const abort = new AbortController();
    let timer: ReturnType<typeof setTimeout> | undefined;
    const read = () => readRevision(pocId, revision, abort.signal)
      .then((next) => {
        if (abort.signal.aborted) return;
        setLoad(next);
        if (next.status === "ok" && next.view.liveRunId) timer = setTimeout(() => void read(), ROLLOUT_POLL_INTERVAL_MS);
      })
      .catch((err: unknown) => {
        if (abort.signal.aborted) return;
        setLoad({ status: "failed", message: err instanceof Error ? err.message : String(err) });
      });
    void read();
    return () => {
      abort.abort();
      if (timer) clearTimeout(timer);
    };
  }, [pocId, revision, valid]);

  if (load.status === "ok") return <PocRevisionDetail view={load.view} steps={load.steps} />;
  const sentence = !valid || load.status === "missing" ? t("pocs.revision.notFound")
    : load.status === "failed" ? t("pocs.revision.failed", { message: load.message })
    : t("pocs.revision.loading");
  const testId = !valid ? "missing" : load.status;
  return (
    <>
      <div className="poc-crumb"><Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link></div>
      <div className="msub note" data-testid={`poc-revision-${testId}`}>{sentence}</div>
    </>
  );
}

export function PocRevisionDetail({ view, steps = null }: { view: PocRevisionView; steps?: RunStepRow[] | null }) {
  const t = useT();
  const full = useShellScope() === "full";
  const blocked = view.state === "blocked";
  const imageStage = view.blockedStage === "image";
  const blocks = (blocked ? blockingVerdict(view)?.blocks : view.verdict?.blocks) ?? [];
  const scans = view.scans ?? UNKNOWN_SCANS;
  return (
    <div data-testid="poc-revision" data-state={view.state}>
      <div className="poc-crumb">
        <Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link> / {view.title ?? view.name} / {t("pocs.revision.crumb", { revision: view.revision })}
      </div>
      <div className="m-head">
        <div>
          <h1 className="poc-rev-title">
            {t("pocs.revision.title", { revision: view.revision })}
            <span className={`poc-badge ${blocked || view.state === "refused" ? "bad" : view.state === "admitted" ? "run" : "ok"}`}
              data-testid="poc-revision-state">
              <span className="poc-badge-dot" aria-hidden="true" />{stateLabel(t, view.state)}
            </span>
          </h1>
          <div className="msub" data-testid="poc-revision-sub">
            {blocked
              ? t(imageStage ? "pocs.revision.sub.blockedImage" : "pocs.revision.sub.blocked", { count: blocks.length })
              : view.digest
                ? t("pocs.revision.sub.built", { digest: view.digest.slice(0, 19) })
              : view.commitSha
                ? t("pocs.revision.sub.committed", { sha: view.commitSha.slice(0, 12) })
                : t("pocs.revision.sub.notCommitted")}
            {full && view.runId && <> <Link href={runPath(view.runId)} data-testid="poc-revision-run">{t("pocs.revision.run")} →</Link></>}
            {full && view.pipelineUrl && (
              <> <a href={view.pipelineUrl} target="_blank" rel="noreferrer" data-testid="poc-revision-pipeline">{t("pocs.revision.pipeline")} ↗</a></>
            )}
          </div>
          {view.latestRevision > view.revision && (
            <div className="poc-meta" data-testid="poc-revision-newer">
              {t("pocs.revision.newer")}{" "}
              <Link href={pocRevisionPagePath(view.pocId, view.latestRevision)}>r{view.latestRevision}</Link>
            </div>
          )}
        </div>
        {blocked && (
          <Link className="btn primary" href={pocNewVersionPath(view.pocId)} data-testid="poc-revision-import">{t("pocs.revision.importFixed")}</Link>
        )}
      </div>
      <RevisionStory pocId={view.pocId} revision={{ ...view, number: view.revision }} steps={steps} url={view.url ?? null}
        live={!!view.runId && view.liveRunId === view.runId} on="revision" whyHref={(stage) => `#poc-scan-${stage === "imageScan" ? "image" : "code"}`}
        testId="poc-revision-story" chainTestId="poc-revision-chain" />
      <div className="poc-cols">
        <div className="poc-col-main">
          {/* 2026-12-02-765fe: the code scan and the image scan, each with its own status, time, findings and notes. */}
          <ScanSection stage="code" fact={scans.code} blocks={view.verdict?.blocks ?? []} notes={view.verdict?.notes ?? []} />
          <ScanSection stage="image" fact={scans.image} blocks={view.blockedStage === "image" ? view.imageVerdict?.blocks ?? [] : []}
            notes={view.imageVerdict?.notes ?? []} pipelineUrl={full ? view.pipelineUrl : null} />
          {/* 2026-12-02-29a3b: who imported, deployed or overruled this revision, and the acts whose commit named it. */}
          <AuditList pocId={view.pocId} audit={view.audit ?? []} />
        </div>
        <div className="poc-col-side">
          {(blocked || view.explanation) && <AgentExplanation explanation={view.explanation} />}
          {blocked && (view.mayOverrule
            ? <OverruleBox pocId={view.pocId} revision={view.revision} />
            : view.whyNot && <div className="poc-why-not" data-testid="poc-revision-why-not">{view.whyNot}</div>)}
        </div>
      </div>
    </div>
  );
}

const STATE_LABELS = {
  admitted: "pocs.revision.state.admitted",
  validated: "pocs.revision.state.validated",
  refused: "pocs.revision.state.refused",
  blocked: "pocs.revision.state.blocked",
  overruled: "pocs.revision.state.overruled",
  built: "pocs.revision.state.built",
} as const;

function stateLabel(t: T, state: string): string {
  return state in STATE_LABELS ? t(STATE_LABELS[state as keyof typeof STATE_LABELS]) : state;
}

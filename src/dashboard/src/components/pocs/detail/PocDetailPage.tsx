"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import { useT } from "@/hooks/useT";
import { pocRolloutPagePath } from "@/lib/pocRevisionPath";
import {
  getPocDetail, getPocRevisions, postPocAct, postPocExtend, postPocReminderSeen, retryPocRevision, type PocActed, type PocActBody,
  type PocAct, type PocDetail, type PocExtended, type PocOverruled, type PocRevisionRow,
} from "@/lib/pocsApi";
import { ActButtons } from "./ActButtons";
import { useActProgress } from "./useActProgress";
import { isClusterAct } from "@/lib/pocClusterActs";
import { actRefusal } from "./actRefusal";
import { AuditList } from "./AuditList";
import { DeleteDialog } from "./DeleteDialog";
import { DeleteZone } from "./DeleteZone";
import { DesiredState } from "./DesiredState";
import { LifetimeBanner } from "./LifetimeBanner";
import { LifetimePanel } from "./LifetimePanel";
import { PocDetailVariables } from "./PocDetailVariables";
import { PeoplePanel } from "./PeoplePanel";
import { PocHeader } from "./PocHeader";
import { ReadinessSetting } from "./ReadinessSetting";
import { TransferCard } from "./TransferCard";
import { TransferredMark } from "./TransferredMark";
import { PocStory } from "../story/PocStory";
import { PocFailureLine } from "../PocFailureLine";
import { ArgoRefusedNote } from "./ArgoRefusedNote";
import { ROLLOUT_POLL_INTERVAL_MS } from "../rollout/PocRolloutPage";
import "@/styles/pocs.css";

// 2026-11-23-c81ed: /pocs/{pocId} — one PoC: its header, what its GitOps folder asks for, its revisions with their
// rollouts, the acts its state admits, the readiness probe, its variables and the audit of its acts. Every act is a
// run; once one is queued the page links its Rollout page and reads the PoC again.
// 2026-11-23-c81ee: its lifetime panel, and a banner while the reminder window is open or once it expired. A page view
// inside the window posts reminders/seen once; the server records it only for the owner. Extend is a run too.
// 2026-12-01-9351b: a People panel in the side rail names the owner and the co-makers and changes who works on it.
// 2026-12-01-7cfbc: the revisions are the PoC's story (PocStory), and the page re-reads itself while the server names a
// run of the PoC under way (liveRunId), so the story advances without a reload; it stops once none is.
// 2026-12-02-8d8d: a cluster act shows its run live in the cluster card (useActProgress, PocActLive) and as a row of the
// story; a delete keeps the started notice.

const POCS_LIST_PATH = "/pocs";

type Load =
  | { status: "loading" }
  | { status: "missing" }
  | { status: "failed"; message: string }
  | { status: "ok"; poc: PocDetail; revisions: PocRevisionRow[] };

export function PocDetailPage({ pocId }: { pocId: number }) {
  const t = useT();
  const [load, setLoad] = useState<Load>({ status: "loading" });
  const valid = Number.isInteger(pocId) && pocId > 0;

  const read = useCallback(async (signal?: AbortSignal) => {
    try {
      const [poc, list] = await Promise.all([getPocDetail(pocId, signal), getPocRevisions(pocId, signal)]);
      if (signal?.aborted) return;
      setLoad(poc ? { status: "ok", poc, revisions: list?.revisions ?? [] } : { status: "missing" });
    } catch (err: unknown) {
      if (signal?.aborted) return;
      setLoad({ status: "failed", message: err instanceof Error ? err.message : String(err) });
    }
  }, [pocId]);

  useEffect(() => {
    if (!valid) return;
    const abort = new AbortController();
    void read(abort.signal);
    return () => abort.abort();
  }, [read, valid]);

  const live = load.status === "ok" && !!load.poc.liveRunId;
  const version = load.status === "ok" ? load.poc : null;
  useEffect(() => {
    if (!live) return;
    const abort = new AbortController();
    const timer = setTimeout(() => void read(abort.signal), ROLLOUT_POLL_INTERVAL_MS);
    return () => {
      abort.abort();
      clearTimeout(timer);
    };
  }, [live, version, read]);

  if (load.status === "ok") {
    return <PocDetailView poc={load.poc} revisions={load.revisions} reread={() => void read()} />;
  }
  const sentence = !valid || load.status === "missing" ? t("pocs.detail.notFound")
    : load.status === "failed" ? t("pocs.detail.failed", { message: load.message })
    : t("pocs.detail.loading");
  return (
    <>
      <div className="poc-crumb"><Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link></div>
      <div className="msub note" data-testid={`poc-detail-${!valid ? "missing" : load.status}`}>{sentence}</div>
    </>
  );
}


export function PocDetailView({ poc, revisions, reread }: { poc: PocDetail; revisions: PocRevisionRow[]; reread: () => void }) {
  const t = useT();
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  // 2026-12-02-8d8d: the cluster card follows stop, start, rollback and apply; only a delete keeps the started notice.
  const [deleting, setDeleting] = useState<PocActed | null>(null);
  const progress = useActProgress(poc);
  const [extended, setExtended] = useState<PocExtended | null>(null);
  const [retried, setRetried] = useState<PocOverruled | null>(null);
  // The delete dialog opens where it was asked for: the danger zone or the expiry banner.
  const [deleteFrom, setDeleteFrom] = useState<"zone" | "banner" | null>(null);
  const seenPosted = useRef(false);
  const lifetime = poc.lifetime ?? null;
  const reminderOpen = !!lifetime && lifetime.windowOpen && !lifetime.expired;

  useEffect(() => {
    if (!reminderOpen || seenPosted.current) return;
    seenPosted.current = true;
    void Promise.resolve().then(() => postPocReminderSeen(poc.id)).catch(() => undefined);
  }, [reminderOpen, poc.id]);

  const onAct = async (act: PocAct, body: PocActBody = {}): Promise<boolean> => {
    setBusy(true);
    setRefusal(null);
    if (isClusterAct(act)) progress.begin(act);
    try {
      const run = await postPocAct(poc.id, act, body);
      if (isClusterAct(act)) progress.queued(run.runId);
      else setDeleting(run);
      reread();
      return true;
    } catch (err) {
      progress.drop();
      setRefusal(actRefusal(t, err));
      return false;
    } finally {
      setBusy(false);
    }
  };

  const onExtend = async () => {
    setBusy(true);
    setRefusal(null);
    try {
      setExtended(await postPocExtend(poc.id));
      reread();
    } catch (err) {
      setRefusal(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };

  // 2026-12-01-7adeb: a failed revision's poc-deploy run again; the page then reads itself and follows the new run.
  const onRetry = async (revision: number) => {
    setBusy(true);
    setRefusal(null);
    try {
      setRetried(await retryPocRevision(poc.id, revision));
      reread();
    } catch (err) {
      setRefusal(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };
  const retry = poc.retryRevision ?? null;
  // 2026-12-02-8d8d: a failed act's alert is the cluster card's; the failure line stays for every other failed last run.
  const actOwnsFailure = progress.card?.kind === "run" && progress.card.last && progress.card.run.outcome === "failed";

  const deleteDialog = poc.acts.delete
    ? <DeleteDialog name={poc.title || poc.name} busy={busy} onAct={onAct} onClose={() => setDeleteFrom(null)} />
    : null;

  return (
    <div className="poc-detail" data-testid="poc-detail" data-state={poc.state}>
      <PocHeader poc={poc} onImageChanged={reread} />
      <TransferredMark poc={poc} />
      {lifetime && (
        <LifetimeBanner poc={poc} lifetime={lifetime} busy={busy} onExtend={() => void onExtend()}
          onDelete={() => setDeleteFrom("banner")}>
          {deleteFrom === "banner" && deleteDialog}
        </LifetimeBanner>
      )}
      {deleting && (
        <div className="poc-acted" role="status" data-testid="poc-detail-acted" data-act="delete">
          {t("pocs.detail.started.delete")}{" "}
          <Link href={pocRolloutPagePath(poc.id, deleting.runId)} data-testid="poc-detail-acted-run">{t("pocs.rollout.title")} →</Link>
        </div>
      )}
      {retried && (
        <div className="poc-acted" role="status" data-testid="poc-detail-retried">
          {t("pocs.retry.started", { revision: retried.revision })}{" "}
          <Link href={pocRolloutPagePath(poc.id, retried.runId)} data-testid="poc-detail-retried-run">{t("pocs.rollout.title")} →</Link>
        </div>
      )}
      {poc.lastFailure && !actOwnsFailure && (
        <PocFailureLine pocId={poc.id} failure={poc.lastFailure} testId="poc-detail-failure" alert busy={busy}
          onRetry={retry !== null ? () => void onRetry(retry) : undefined} />
      )}
      {refusal && <div className="poc-refusal" role="alert" data-testid="poc-detail-refusal">{refusal}</div>}
      {!poc.lastFailure && <ArgoRefusedNote pocId={poc.id} revisions={revisions} />}
      <div className="poc-cols poc-detail-cols">
        <div className="poc-col-main">
          <PocStory poc={poc} revisions={revisions} mayRollBack={poc.acts.rollback} busy={busy || !!progress.busyAct} onAct={onAct}
            onRetry={(revision) => void onRetry(revision)} />
          <PocDetailVariables pocId={poc.id} mayAct={poc.mayAct} onSaved={reread} />
          <AuditList pocId={poc.id} audit={poc.audit} />
        </div>
        <div className="poc-col-side">
          {lifetime && <LifetimePanel lifetime={lifetime} busy={busy} extended={extended} onExtend={() => void onExtend()} />}
          {/* 2026-12-01-9351b: who works on it. */}
          {poc.makers && <PeoplePanel key={JSON.stringify(poc.makers)} pocId={poc.id} makers={poc.makers} onChanged={reread} />}
          <DesiredState desired={poc.desired} />
          <ActButtons poc={poc} busy={busy} onAct={onAct} progress={progress} />
          <ReadinessSetting key={poc.desired.readinessPath ?? "tcp"} current={poc.desired.readinessPath}
            maxChars={poc.readinessPathMaxChars} enabled={poc.acts.apply} busy={busy} onAct={onAct} />
          {/* 2026-12-01-bfd2b: an admin hands the PoC over to a project; not a danger, so above the zone. */}
          <TransferCard poc={poc} onDone={reread} />
          {/* 2026-12-01-e317: the rarest and only irreversible act, apart at the end of the rail. */}
          <DeleteZone poc={poc} busy={busy} onAct={onAct} deleting={deleteFrom === "zone"}
            setDeleting={(open) => setDeleteFrom(open ? "zone" : null)} />
        </div>
      </div>
    </div>
  );
}

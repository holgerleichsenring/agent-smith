"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState, type ReactNode } from "react";
import { usePathname, useRouter } from "next/navigation";
import { useT } from "@/hooks/useT";
import { ApiResponseError } from "@/lib/apiResponse";
import { pocRolloutPagePath, pocSectionOf, type PocSection } from "@/lib/pocRevisionPath";
import {
  getPocDetail, getPocRevisions, postPocAct, postPocExtend, postPocReminderSeen, retryPocRevision, type PocActBody,
  type PocAct, type PocDetail, type PocExtended, type PocOverruled, type PocRevisionRow,
} from "@/lib/pocsApi";
import { useActProgress } from "./useActProgress";
import { isClusterAct } from "@/lib/pocClusterActs";
import { actRefusal } from "./actRefusal";
import { DeploymentsTable } from "./DeploymentsTable";
import { DeleteDialog, type DeleteAct } from "./DeleteDialog";
import { DeleteZone, mayShowDeleteZone } from "./DeleteZone";
import { PocActLive } from "./PocActLive";
import { PocSectionNav } from "./PocSectionNav";
import { OverviewSection } from "./OverviewSection";
import { GeneralSection } from "./GeneralSection";
import { WithSectionNav } from "@/components/shell/SectionNav";
import { LifetimeBanner } from "./LifetimeBanner";
import { LifetimePanel } from "./LifetimePanel";
import { PocDetailVariables } from "./PocDetailVariables";
import { PeoplePanel } from "./PeoplePanel";
import { PocHeader } from "./PocHeader";
import { ReadinessSetting } from "./ReadinessSetting";
import { TransferCard } from "./TransferCard";
import { TransferredMark } from "./TransferredMark";
import { UndeployedBanner } from "./UndeployedBanner";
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
// 2026-12-02-765fd: the page is a frame — header, the act under way, banners and notices — and four tabs with their own
// addresses (Running, History, Settings, People). The route group's layout mounts it once, so its reads, polling and act
// state live across tab switches; the tab comes from the address.
// 2026-12-02-765fa: a failed later read keeps the page and says so; every read goes through one latest-wins guard; the
// page reads again while it follows a run — one the server names live or a pending act's — and a variables save shows
// its apply in the cluster card from the click.
// 2026-12-02-765fb: a deployment's delete is a cluster act like the others; Delete PoC keeps the started notice, and once
// its run deleted the row the page's 404 says the PoC was deleted. A PoC that is not deployed shows when and by whom, and
// offers its newest deployed revision again.
// 2026-12-02-29a3a: the tabs became sections with the shared section nav beside the frame — Overview, Deployments, and
// Settings as General, Variables, Readiness, People and the Danger zone, each with its own address.
// 2026-12-02-29a3b: Deployments is one table of the revisions (DeploymentsTable); the audit moved onto each revision's
// page, and what belongs to no revision onto the Overview.
// 2026-12-02-7754: Delete PoC is followed like every act (its card, every act waiting); once a read finds the PoC it
// started gone, the page goes to the list, which says it was deleted. A failed one is offered again in the danger zone.

const POCS_LIST_PATH = "/pocs";

/** 2026-12-02-7754: the list, saying which PoC was deleted. */
export function pocsDeletedPath(title: string): string {
  return `${POCS_LIST_PATH}?deleted=${encodeURIComponent(title)}`;
}

// 2026-12-02-765fa: once the page has loaded, a failed read keeps the last good answer (`stale` says why) and the view
// stays mounted, so a pending act survives it.
export interface PocReads {
  /** Why the last read failed while the page shows the answer before it, or null. */
  stale: string | null;
  /** Reads settled so far, answered or failed: the next poll arms after either. */
  settled: number;
  /** The request number of the answer on the page: reads are numbered when they start. */
  request: number;
  /** Why the last read failed, as the server refused it: 401/403 end the retries. */
  refused: boolean;
}

type Load =
  | { status: "loading" }
  | { status: "missing" }
  | { status: "failed"; message: string }
  | { status: "ok"; poc: PocDetail; revisions: PocRevisionRow[]; reads: PocReads };

function messageOf(err: unknown): string {
  return err instanceof Error ? err.message : String(err);
}

function isSignInRefusal(err: unknown): boolean {
  return err instanceof ApiResponseError && (err.status === 401 || err.status === 403);
}

function afterFailure(was: Load, err: unknown): Load {
  const message = messageOf(err);
  if (was.status !== "ok") return { status: "failed", message };
  return { ...was, reads: { ...was.reads, stale: message, refused: isSignInRefusal(err), settled: was.reads.settled + 1 } };
}

function afterAnswer(was: Load, poc: PocDetail | null, revisions: PocRevisionRow[], request: number): Load {
  if (!poc) return { status: "missing" };
  const settled = (was.status === "ok" ? was.reads.settled : 0) + 1;
  return { status: "ok", poc, revisions, reads: { stale: null, refused: false, settled, request } };
}

/** Reads the PoC; the latest read wins — an answer to an older read, or to an aborted one, is dropped. */
function usePocRead(pocId: number) {
  const [load, setLoad] = useState<Load>({ status: "loading" });
  const latest = useRef(0);
  const read = useCallback(async (signal?: AbortSignal) => {
    const mine = ++latest.current;
    const current = () => mine === latest.current && !signal?.aborted;
    try {
      const [poc, list] = await Promise.all([getPocDetail(pocId, signal), getPocRevisions(pocId, signal)]);
      if (current()) setLoad((was) => afterAnswer(was, poc, list?.revisions ?? [], mine));
    } catch (err: unknown) {
      if (current()) setLoad((was) => afterFailure(was, err));
    }
  }, [pocId]);
  // Leaving the page (or another PoC) drops every read still under way.
  const forget = useCallback(() => void (latest.current += 1), []);
  /** The number of the newest read started so far. */
  const issued = useCallback(() => latest.current, []);
  return { load, read, forget, issued };
}

export function PocDetailPage({ pocId, section }: { pocId: number; section?: PocSection }) {
  const pathname = usePathname();
  const shown = section ?? pocSectionOf(pathname);
  const t = useT();
  const { load, read, forget, issued } = usePocRead(pocId);
  // 2026-12-02-765fb: Delete PoC was started from this page, so a later 404 means it is gone, not that it never was.
  // 2026-12-02-7754: it holds the title the list then names.
  const [removed, setRemoved] = useState<string | null>(null);
  const onRemoved = useCallback((title: string) => setRemoved(title), []);
  const valid = Number.isInteger(pocId) && pocId > 0;

  useEffect(() => {
    if (!valid) return;
    const abort = new AbortController();
    void read(abort.signal);
    return () => {
      abort.abort();
      forget();
    };
  }, [read, forget, valid]);
  const reread = useCallback(() => void read(), [read]);

  if (load.status === "ok") {
    return (
      <PocDetailView poc={load.poc} revisions={load.revisions} reread={reread} reads={load.reads} issued={issued} onRemoved={onRemoved}
        section={shown} />
    );
  }
  if (removed !== null && load.status === "missing") {
    return (
      <PocFrame>
        <GoToList title={removed} />
        <div className="poc-crumb"><Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link></div>
        <div className="msub note" data-testid="poc-detail-removed">
          {t("pocs.detail.removed")}{" "}<Link href={POCS_LIST_PATH} data-testid="poc-detail-removed-list">{t("pocs.detail.removed.back")}</Link>
        </div>
      </PocFrame>
    );
  }
  const sentence = !valid || load.status === "missing" ? t("pocs.detail.notFound")
    : load.status === "failed" ? t("pocs.detail.failed", { message: load.message })
    : t("pocs.detail.loading");
  return (
    <PocFrame>
      <div className="poc-crumb"><Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link></div>
      <div className="msub note" data-testid={`poc-detail-${!valid ? "missing" : load.status}`}>{sentence}</div>
    </PocFrame>
  );
}

/** 2026-12-02-29a3a: the page's own frame in the PoCs list's look; the section nav, once the PoC is read, sits beside it. */
function PocFrame({ nav, children }: { nav?: ReactNode; children: ReactNode }) {
  const page = (
    <div className="mock-shell mock-tickets mock-pocs">
      <main className="main">{children}</main>
    </div>
  );
  return nav ? <WithSectionNav nav={nav}>{page}</WithSectionNav> : page;
}

/** 2026-12-02-7754: replaces the address with the list's, which says the PoC was deleted. */
function GoToList({ title }: { title: string }) {
  const router = useRouter();
  useEffect(() => {
    router.replace(pocsDeletedPath(title));
  }, [router, title]);
  return null;
}

/** 2026-12-02-765fa: reads the PoC again a moment after each settled read while a run is followed or the last read failed. */
function useFollowReads(following: boolean, settled: number, reread: () => void) {
  useEffect(() => {
    if (!following) return;
    const timer = setTimeout(reread, ROLLOUT_POLL_INTERVAL_MS);
    return () => clearTimeout(timer);
  }, [following, settled, reread]);
}

interface PocDetailViewProps {
  poc: PocDetail;
  revisions: PocRevisionRow[];
  reread: () => void;
  reads: PocReads;
  issued: () => number;
  /** 2026-12-02-765fb: Delete PoC was queued; 2026-12-02-7754: with the PoC's title. */
  onRemoved?: (title: string) => void;
  /** 2026-12-02-29a3a: the section the address names. */
  section?: PocSection;
}

export function PocDetailView({ poc, revisions, reread, reads, issued, onRemoved, section = "overview" }: PocDetailViewProps) {
  const t = useT();
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  // 2026-12-02-8d8d: the cluster card follows stop, start, rollback, apply, (765fb) a deployment's delete and (7754)
  // Delete PoC.
  const progress = useActProgress(poc, reads.request, issued, revisions);
  const stale = reads.stale;
  useFollowReads(!reads.refused && (progress.following || stale !== null), reads.settled, reread);
  const [extended, setExtended] = useState<PocExtended | null>(null);
  const [retried, setRetried] = useState<PocOverruled | null>(null);
  // A delete dialog opens where it was asked for: the danger zone (for either act) or the expiry banner (the deployment's).
  const [zoneDelete, setZoneDelete] = useState<DeleteAct | null>(null);
  const [bannerDelete, setBannerDelete] = useState(false);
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
      if (act === "remove") onRemoved?.(poc.title || poc.name);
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

  const waits = busy || !!progress.busyAct || progress.otherRun;
  const deleteDialog = poc.acts.delete
    ? <DeleteDialog act="delete" name={poc.title || poc.name} busy={busy} waits={waits} onAct={onAct} onClose={() => setBannerDelete(false)} />
    : null;

  // 2026-12-02-29a3a: each section on its own; every component still lives once.
  const panels: Record<PocSection, ReactNode> = {
    overview: <OverviewSection poc={poc} revisions={revisions} busy={busy} onAct={onAct} progress={progress} />,
    deployments: (
      <div className="poc-tab-panel" data-testid="poc-section-deployments">
        <DeploymentsTable poc={poc} revisions={revisions} busy={busy || !!progress.busyAct} onAct={onAct}
          onRetry={(revision) => void onRetry(revision)} />
      </div>
    ),
    general: <GeneralSection poc={poc} onChanged={reread}
      lifetime={lifetime && <LifetimePanel lifetime={lifetime} busy={waits} extended={extended} onExtend={() => void onExtend()} />} />,
    variables: (
      <div className="poc-tab-panel" data-testid="poc-section-variables">
        <PocDetailVariables pocId={poc.id} mayAct={poc.mayAct} onSaved={reread} apply={progress} waits={waits} />
      </div>
    ),
    readiness: (
      <div className="poc-tab-panel" data-testid="poc-section-readiness">
        <ReadinessSetting key={poc.desired.readinessPath ?? "tcp"} current={poc.desired.readinessPath}
          maxChars={poc.readinessPathMaxChars} enabled={poc.acts.apply} busy={waits} onAct={onAct} />
      </div>
    ),
    people: (
      <div className="poc-tab-panel" data-testid="poc-section-people">
        {/* 2026-12-01-9351b: who works on it. */}
        {poc.makers && <PeoplePanel key={JSON.stringify(poc.makers)} pocId={poc.id} makers={poc.makers} onChanged={reread} />}
        <p className="poc-meta" data-testid="poc-people-project">{t("pocs.people.project")} <span className="mono">{poc.project}</span></p>
        {/* 2026-12-01-bfd2b: an admin hands the PoC over to a project. */}
        <TransferCard poc={poc} onDone={reread} />
      </div>
    ),
    // 2026-12-01-e317: the rarest and only irreversible acts, apart at the end.
    danger: (
      <div className="poc-tab-panel" data-testid="poc-section-danger">
        {mayShowDeleteZone(poc)
          ? <DeleteZone poc={poc} busy={busy} progress={progress} onAct={onAct} deleting={zoneDelete} setDeleting={setZoneDelete} />
          : <p className="poc-meta" data-testid="poc-section-danger-none">{t("pocs.sections.danger.none")}</p>}
      </div>
    ),
  };
  const card = progress.card;
  // 2026-12-02-7754: a remove seen running — started here, elsewhere or before a reload — means a later 404 is its end.
  const removeRunning = card?.kind === "run" && card.run.act === "remove" && card.run.outcome === "running";
  const title = poc.title || poc.name;
  useEffect(() => {
    if (removeRunning) onRemoved?.(title);
  }, [removeRunning, title, onRemoved]);

  const nav = <PocSectionNav pocId={poc.id} title={poc.title || poc.name} section={section} danger={mayShowDeleteZone(poc)} />;
  return (
    <PocFrame nav={nav}>
      <div className="poc-detail" data-testid="poc-detail" data-state={poc.state} data-section={section}>
        <PocHeader poc={poc} />
        {/* 2026-12-02-765fd: the act under way sits under the header on every section. */}
        {card && (
          <PocActLive key={card.kind === "run" ? card.run.runId : "pending"} pocId={poc.id} card={card} version={poc}
            blocked={waits} acts={poc.acts} onRetry={(act) => (act === "remove" ? setZoneDelete("remove") : void onAct(act))} show="open" />
        )}
        {/* 2026-12-02-29a3c: a revision on its way, in the same card, on every section — unless an act holds the card. */}
        {progress.revision && !progress.busyAct && (
          <PocActLive key={`revision-${progress.revision.number}`} pocId={poc.id} card={{ kind: "revision", row: progress.revision }}
            version={poc} url={poc.url} blocked acts={poc.acts} onRetry={() => undefined} show="open" />
        )}
        <TransferredMark poc={poc} />
        {lifetime && (
          <LifetimeBanner poc={poc} lifetime={lifetime} busy={waits} onExtend={() => void onExtend()}
            onDelete={() => setBannerDelete(true)}>
            {bannerDelete && deleteDialog}
          </LifetimeBanner>
        )}
        {poc.state === "undeployed" && <UndeployedBanner poc={poc} revisions={revisions} busy={waits} onAct={onAct} />}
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
        {stale !== null && <div className="poc-meta" role="status" data-testid="poc-detail-stale">{t("pocs.detail.stale", { message: stale })}</div>}
        {!poc.lastFailure && <ArgoRefusedNote pocId={poc.id} revisions={revisions} />}
        {panels[section]}
      </div>
    </PocFrame>
  );
}

// 2026-11-23-933da: GET /api/pocs — the PoCs the caller may see, whether they may import, and the targets. The status
// IS the feature switch: 200 = on and readable, 404 = pocs.enabled is off, 403 = the caller lacks pocs.read. It is
// asked with or without a token, so an installation without sign-in learns the switch too.

import type { PocScanFacts } from "@/lib/pocScans";
import { ApiResponseError, apiFetch, readJson, refused } from "@/lib/apiResponse";

export const POCS_PATH = "/api/pocs";

/** The states a PoC row carries; later specs write them, this one only reads them. 2026-12-02-765fb: undeployed replaces
 *  deleted — a deleted PoC has no row. */
export type PocState = "importing" | "refused" | "blocked" | "ready" | "failed" | "stopped" | "undeployed";

export interface PocRow {
  id: number;
  /** 2026-12-01-b518d: the technical key — fixed; names the branch, namespace, file and image. */
  name: string;
  /** 2026-12-01-b518d: what people call it; editable, not unique. */
  title: string;
  /** 2026-12-01-b518d: the subdomain it is reached at (host = the target's domain pattern with it); editable, unique per target. */
  address: string;
  project: string;
  target: string;
  /** The address from the target's domain pattern; null while the target names none. */
  host: string | null;
  state: string;
  ownerName: string;
  lastRunId: string | null;
  /** 2026-11-23-933dc: the PoC's newest revision, which a blocked PoC's card links to; null before the first one. */
  latestRevision: number | null;
  /** 2026-11-23-c81ee: when the PoC expires and what may be done about it; null for a deleted or refused PoC or when its
   *  target is no longer configured. */
  lifetime?: PocLifetime | null;
  /** 2026-12-01-7cfbc: https://host while the PoC is ready and has a host; the card links it. */
  url?: string | null;
  /** 2026-12-01-b518b: its last run, when that finished without success. */
  lastFailure?: PocLastFailure | null;
  /** 2026-12-01-b518c: the version of its picture; null shows the built-in app icon. */
  imageVersion?: string | null;
  /** 2026-12-01-9351b: the caller works on it as a co-maker. */
  sharedWithYou?: boolean;
}

/** 2026-12-01-b518b: a PoC's last run that failed — its sentence is null when the run left none. */
export interface PocLastFailure {
  runId: string;
  pipeline: string;
  sentence: string | null;
  /** ISO timestamp. */
  at: string;
}

/** 2026-11-23-c81ee: a PoC's lifetime as the server computed it. */
export interface PocLifetime {
  /** ISO timestamp. */
  expiresAt: string;
  /** Whole days, 0 once expired. */
  daysLeft: number;
  /** The reminder window is open and the PoC has not expired yet. */
  windowOpen: boolean;
  expired: boolean;
  extensions: number;
  /** pocs.lifetime.max_owner_extensions. */
  ownerAllowance: number;
  mayExtend: boolean;
}

export interface PocTarget {
  name: string;
  sourceRepo: string;
  root: string;
}

export interface PocList {
  pocs: PocRow[];
  mayImport: boolean;
  targets: PocTarget[];
}

/** What the read said: the list, the feature off, or no permission to see it. */
export type PocsRead = { status: "on"; list: PocList } | { status: "off" } | { status: "forbidden" };

export async function fetchPocs(signal?: AbortSignal): Promise<PocsRead> {
  const res = await apiFetch(POCS_PATH, { signal });
  if (res.status === 404) return { status: "off" };
  if (res.status === 403 || res.status === 401) return { status: "forbidden" };
  if (!res.ok) throw await refused(res, POCS_PATH);
  return { status: "on", list: await readJson<PocList>(res, POCS_PATH) };
}

// 2026-11-23-933db: importing a ZIP is two calls. The upload sends the archive; the server checks what the ZIP declares
// and answers with the checks passed, a proposed name and, when the ZIP looks like one of the caller's PoCs, how it
// compares. The import then names the choice and queues the run that checks the archive again.

export const POC_UPLOADS_PATH = "/api/pocs/uploads";

/** The keys of the checks an upload passed, in display order. */
export type PocCheckKey = "paths" | "kinds" | "bounds" | "forbidden" | "dockerfile" | "expose";

/** How the upload compares with the latest checked revision of the PoC it looks like. */
export interface PocUploadMatch {
  pocId: number;
  pocName: string;
  /** 2026-12-01-b518d: what people call that PoC. */
  title?: string | null;
  revision: number | null;
  added: number;
  changed: number;
  removed: number;
  unchanged: number;
  ratioPercent: number;
  portChanged: boolean;
  entrypointChanged: boolean;
  previousPort: number | null;
  /** "ask": the ZIP differs enough that replacing needs a confirmation. */
  verdict: "same" | "ask";
}

export interface PocUpload {
  uploadId: string;
  fileName: string;
  target: string;
  port: number;
  entryCount: number;
  unpackedBytes: number;
  /** 2026-12-01-b518d: a title and an address proposed from the file name. */
  proposedTitle: string;
  proposedAddress: string;
  checks: string[];
  match: PocUploadMatch | null;
}

export type PocImportChoice = "new" | "replace";

export interface PocImportBody {
  choice: PocImportChoice;
  target?: string;
  /** 2026-12-01-b518d: for a new PoC — what people call it, and the address it is reached at. */
  title?: string;
  address?: string;
  /** For a replace. */
  pocId?: number;
  /** Replace although the upload's verdict was "ask". */
  confirmed?: boolean;
  /** 2026-11-23-933dg: the PoC's variables, written by a poc-variables run before poc-deploy is queued; omitted when none.
   *  A failed variables run answers 422 with its line and queues nothing. */
  variables?: PocVariableInput[];
}

/** 2026-11-23-933dg: one variable as it is sent — a secret one is sealed, a plain one is committed in plain text. */
export interface PocVariableInput {
  name: string;
  secret: boolean;
  value: string;
}

export interface PocImported {
  pocId: number;
  revision: number;
  runId: string;
}

/** One .zip, and the target when several are configured. A refusal throws with the server's sentence as its reason. */
export async function uploadPocZip(file: File, target?: string, pocId?: number, signal?: AbortSignal): Promise<PocUpload> {
  const form = new FormData();
  form.append("file", file, file.name);
  if (target) form.append("target", target);
  // 2026-12-01-7adea: the PoC this ZIP is the next version of — the upload is compared with it, on its target.
  if (pocId !== undefined) form.append("poc", String(pocId));
  const res = await apiFetch(POC_UPLOADS_PATH, { method: "POST", body: form, signal });
  if (!res.ok) throw await refusedAsSaid(res, POC_UPLOADS_PATH);
  return readJson<PocUpload>(res, POC_UPLOADS_PATH);
}

/** Import an upload as a new PoC or as the next revision of one; the answer names the run that checks it. */
export async function importPocUpload(uploadId: string, body: PocImportBody, signal?: AbortSignal): Promise<PocImported> {
  const path = `${POC_UPLOADS_PATH}/${encodeURIComponent(uploadId)}/import`;
  const res = await apiFetch(path, {
    method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body), signal,
  });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocImported>(res, path);
}

// 2026-11-23-933dc: one revision of a PoC as the scan gate left it — what blocks, what is only a note, the agent's
// explanation, and whether the caller may overrule it. A foreign PoC or a caller who may not read its runs gets an
// empty 404, read here as "not found".

/** The states a revision carries. */
/** 2026-11-23-933dd: built — the image was built, scanned and pushed. */
export type PocRevisionState = "admitted" | "validated" | "refused" | "blocked" | "overruled" | "built";

export type PocFindingKind = "secret" | "vulnerability" | "note";

export interface PocScanFinding {
  id: string;
  kind: PocFindingKind | string;
  ruleId: string;
  file: string;
  line: number | null;
  title: string;
  detail: string;
  /** The line with the secret masked; never the value itself. */
  maskedSnippet: string | null;
  fix: string | null;
  aliases: string[];
}

export interface PocScanVerdict {
  blocks: PocScanFinding[];
  notes: PocScanFinding[];
  isBlocked: boolean;
  overrulable: boolean;
}

export interface PocRevisionView {
  pocId: number;
  name: string;
  /** 2026-12-01-b518d: what people call the PoC. */
  title?: string | null;
  revision: number;
  latestRevision: number;
  state: PocRevisionState | string;
  runId: string | null;
  commitSha: string | null;
  verdict: PocScanVerdict | null;
  /** The agent's explanation of a blocked verdict: untrusted text, rendered as text only. */
  explanation: string | null;
  mayOverrule: boolean;
  /** The server's sentence why the caller may not overrule; null when they may. */
  whyNot: string | null;
  /** 2026-11-23-933dd: the stage a blocked revision is blocked at; null when not blocked. */
  blockedStage?: "code" | "image" | string | null;
  /** 2026-11-23-933dd: the image scan's verdict — its blocks, or the notes of a pushed image. */
  imageVerdict?: PocScanVerdict | null;
  /** 2026-11-23-933dd: the pushed digest the registry confirmed. */
  digest?: string | null;
  /** 2026-11-23-933dd: the source repo host's pipeline run that builds the revision. */
  pipelineUrl?: string | null;
  /** 2026-12-01-7cfbc: when it was uploaded (ISO), how its latest rollout follow ended and when, and the PoC's run still
   *  under way — the page re-reads while it is set. */
  uploadedAt?: string | null;
  rolloutState?: PocRolloutState | null;
  rolloutAt?: string | null;
  liveRunId?: string | null;
  /** 2026-12-02-765fe: its code scan and its image scan, told apart. */
  scans?: PocScanFacts | null;
  /** 2026-12-02-29a3b: the PoC's audit entries recorded with this revision, oldest first. */
  audit?: PocAuditEntry[];
  /** 2026-12-02-d593: the PoC runs this revision; the address that answered without Argo CD; the PoC's link while ready. */
  current?: boolean;
  liveUrl?: string | null;
  url?: string | null;
}


export interface PocOverruled {
  pocId: number;
  revision: number;
  runId: string;
}

export function pocRevisionPath(pocId: number, revision: number): string {
  return `${POCS_PATH}/${encodeURIComponent(String(pocId))}/revisions/${encodeURIComponent(String(revision))}`;
}

/** One revision, or null when the server answers it is not there (a foreign PoC answers the same empty 404). */
export async function getPocRevision(pocId: number, n: number, signal?: AbortSignal): Promise<PocRevisionView | null> {
  const path = pocRevisionPath(pocId, n);
  const res = await apiFetch(path, { signal });
  if (res.status === 404) return null;
  if (!res.ok) throw await refused(res, path);
  return readJson<PocRevisionView>(res, path);
}

/** Lift a revision's vulnerability block with a reason; the answer names the run that commits it. A refusal throws with
 *  the server's sentence as its reason. */
export async function overrulePocRevision(pocId: number, n: number, reason: string, signal?: AbortSignal): Promise<PocOverruled> {
  const path = `${pocRevisionPath(pocId, n)}/overrule`;
  const res = await apiFetch(path, {
    method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ reason }), signal,
  });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocOverruled>(res, path);
}

/** 2026-12-01-7adeb: start a failed revision's poc-deploy run again — the same revision, no new upload. The answer names
 *  the run; a refusal throws with the server's sentence as its reason. */
export async function retryPocRevision(pocId: number, n: number, signal?: AbortSignal): Promise<PocOverruled> {
  const path = `${pocRevisionPath(pocId, n)}/retry`;
  const res = await apiFetch(path, { method: "POST", signal });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocOverruled>(res, path);
}

// The upload routes answer a refusal as one plain sentence that names the file, the value and the config key; it is
// carried whole as the reason, not cut or parsed. A missing permission or sign-in stays the shared refusal.
async function refusedAsSaid(res: Response, path: string): Promise<Error> {
  if (res.status === 401 || res.status === 403) return refused(res, path);
  const text = (await res.text().catch(() => "")).trim();
  return new ApiResponseError(path, res.status, `HTTP ${res.status}${text ? ` — ${text}` : ""}`, text || null);
}

// 2026-11-23-933dd: POST /api/pocs/targets/{name}/install — a pocs.admin holder starts the run that writes the target's
// build pipeline into its source repo. The answer is how that run ended: the commit, or why nothing was written.
export interface PocTargetInstalled {
  target: string;
  succeeded: boolean;
  message: string;
  runId: string;
}

export async function installPocTarget(name: string, signal?: AbortSignal): Promise<PocTargetInstalled> {
  const path = `${POCS_PATH}/targets/${encodeURIComponent(name)}/install`;
  const res = await apiFetch(path, { method: "POST", signal });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocTargetInstalled>(res, path);
}

// 2026-11-23-933dg: a PoC's variables. GET lists them — a secret one never with its value, a plain one with it. PUT sets
// and deletes them through a poc-variables run and answers that run's line; a refusal is a plain sentence (400, 404
// empty, 409 while another run of the PoC is live, 422, 503). A change applies at the PoC's next deploy.

export type PocVariableKind = "secret" | "plain";

export interface PocVariableView {
  name: string;
  kind: PocVariableKind;
  setBy: string;
  setAt: string;
  /** The value of a plain variable; always null for a secret one. */
  value: string | null;
}

export interface PocVariables {
  variables: PocVariableView[];
}

export interface PocVariablesChange {
  set: PocVariableInput[];
  delete: string[];
}

export interface PocVariablesWritten {
  runId: string;
  line: string;
  /** 2026-11-23-c81ed: the poc-apply run queued after the write, which applies the change at once; null when none was. */
  applyRunId?: string | null;
  /** 2026-11-23-c81ed: the server's sentence why the apply could not be queued (a live run, say); null when it was. */
  applyNote?: string | null;
}

export function pocVariablesPath(pocId: number): string {
  return `${POCS_PATH}/${encodeURIComponent(String(pocId))}/variables`;
}

export async function getPocVariables(pocId: number, signal?: AbortSignal): Promise<PocVariables> {
  const path = pocVariablesPath(pocId);
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocVariables>(res, path);
}

export async function putPocVariables(pocId: number, body: PocVariablesChange, signal?: AbortSignal): Promise<PocVariablesWritten> {
  const path = pocVariablesPath(pocId);
  const res = await apiFetch(path, {
    method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body), signal,
  });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocVariablesWritten>(res, path);
}

// 2026-11-23-c81ec: GET /api/pocs/{pocId}/rollouts/{runId} — one poc-deploy run's rollout as the Poc and its revision
// recorded it. rolloutState is null while the run still follows Argo CD; url is set only once it settled healthy. A
// foreign PoC or run answers an empty 404, read here as "not found".

// 2026-12-02-d5ff: unfollowed (Argo CD not connected) and refused (Argo CD refused to be read) — committed, not followed.
export type PocRolloutState = "healthy" | "failed" | "unfollowed" | "refused";

export interface PocRolloutView {
  pocId: number;
  name: string;
  /** 2026-12-01-b518d: what people call the PoC. */
  title?: string | null;
  runId: string;
  revision: number | null;
  /** The Poc row's state (importing, ready, failed, stopped, …). */
  state: PocState | string;
  rolloutState: PocRolloutState | null;
  /** ISO timestamp of the reading that settled the rollout. */
  rolloutAt: string | null;
  /** https://<host>, only once the rollout settled healthy. */
  url: string | null;
  /** The source repo host's build pipeline run. */
  pipelineUrl: string | null;
  sourceCommitSha: string | null;
  gitopsCommitSha: string | null;
  gitopsCommitUrl: string | null;
  /** 2026-12-02-d593: the run's pipeline — poc-deploy for a revision's way, poc-stop and the other acts otherwise. */
  pipeline?: string | null;
}

export function pocRolloutPath(pocId: number, runId: string): string {
  return `${POCS_PATH}/${encodeURIComponent(String(pocId))}/rollouts/${encodeURIComponent(runId)}`;
}

export async function getPocRollout(pocId: number, runId: string, signal?: AbortSignal): Promise<PocRolloutView | null> {
  const path = pocRolloutPath(pocId, runId);
  const res = await apiFetch(path, { signal });
  if (res.status === 404) return null;
  if (!res.ok) throw await refused(res, path);
  return readJson<PocRolloutView>(res, path);
}

// 2026-11-23-c81ed: GET /api/pocs/{pocId} — one PoC as its detail page shows it: the desired state, a pending delete,
// the acts PocActPlan admits from its state for this caller, and the audit of its acts, oldest first. GET
// /api/pocs/{pocId}/revisions lists its revisions newest first. POST /api/pocs/{pocId}/acts/{act} starts the run that
// changes the desired state and commits it; a refusal is one plain sentence (400, 409 while a run is live or when the
// state does not admit the act), a foreign PoC an empty 404.

// 2026-12-02-765fb: delete deletes the deployment (the PoC stays, not deployed); remove deletes the PoC with its data.
export type PocAct = "stop" | "start" | "rollback" | "apply" | "delete" | "remove";

export interface PocDesired {
  replicas: number;
  revision: number | null;
  imageDigest: string | null;
  readinessPath: string | null;
}

export interface PocAuditEntry {
  /** ISO timestamp. */
  at: string;
  actor: string;
  /** imported, overruled, deployed, stopped, started, rolled-back, deleted (the deployment), extended, expired. */
  act: string;
  reason: string | null;
  runId: string | null;
  /** 2026-12-02-29a3b: the revision the entry's event named; null for an act without one and for older entries. */
  revision?: number | null;
}

export interface PocDetail {
  id: number;
  /** 2026-12-01-b518d: see PocRow — name is the key, title and address what people see and edit. */
  name: string;
  title: string;
  address: string;
  project: string;
  target: string;
  host: string | null;
  url: string | null;
  state: PocState | string;
  ownerName: string;
  lastRunId: string | null;
  desired: PocDesired;
  deletePending: boolean;
  mayAct: boolean;
  /** What PocActPlan admits from this state; all false when the caller may not act. */
  acts: Record<PocAct, boolean>;
  readinessPathMaxChars: number;
  /** Oldest first. */
  audit: PocAuditEntry[];
  /** 2026-11-23-c81ee: see PocRow.lifetime. */
  lifetime?: PocLifetime | null;
  /** 2026-12-01-7cfbc: the PoC's run still under way, or null — the page re-reads while it is set. */
  liveRunId?: string | null;
  /** 2026-12-01-b518b: see PocRow.lastFailure. */
  lastFailure?: PocLastFailure | null;
  /** 2026-12-01-b518c: see PocRow.imageVersion. */
  imageVersion?: string | null;
  /** 2026-12-01-7adeb: the revision Retry starts again, or null when none is offered. */
  retryRevision?: number | null;
  /** 2026-12-01-bfd2b: whether the caller may hand the PoC over to a project (pocs.admin). */
  mayTransfer?: boolean;
  /** 2026-12-01-bfd2b: its hand-overs, newest first. */
  transfers?: PocTransfer[];
  /** 2026-12-01-9351b: who makes it — the People panel. */
  makers?: PocMakers | null;
  /** 2026-12-02-8d8d: its cluster-act runs, newest first — the live card in "In the cluster" and the story's act rows. */
  actRuns?: PocActRun[];
}

/** 2026-12-02-8d8d: the acts whose run the cluster card follows live; 2026-12-02-765fb: a deployment's delete too;
 *  2026-12-02-7754: and Delete PoC (remove). */
export type PocClusterAct = Extract<PocAct, "stop" | "start" | "rollback" | "apply" | "delete" | "remove">;

/** 2026-12-02-8d8d: one cluster-act run. actor is null until the act's commit landed; a failed run carries its sentence;
 *  expiry marks the lifetime pass's stop. */
export interface PocActRun {
  runId: string;
  act: PocClusterAct;
  actor: string | null;
  byYou: boolean;
  /** ISO timestamps. */
  startedAt: string;
  finishedAt: string | null;
  outcome: "running" | "done" | "failed";
  reason: string | null;
  expiry: boolean;
}

// 2026-12-01-bfd2b: an admin hands a PoC over to a project — GET /api/pocs/{id}/transfer lists the projects it may go to,
// POST starts the transfer (a run copies the code onto a branch, then a Work it out conversation starts) and answers 202
// with the run and the conversation; a refusal is one plain sentence (403, 400, 409, 422).

/** One hand-over; sessionId and dialogId only for the admin who owns the conversation. */
export interface PocTransfer {
  project: string;
  by: string;
  /** ISO timestamp. */
  at: string;
  repo: string;
  branch: string;
  sessionId: string | null;
  dialogId: string | null;
}

export interface PocTransferTarget {
  project: string;
  repos: string[];
}

/** Where the code lands in any project's repo, and the projects the caller may hand the PoC to. */
export interface PocTransferChoices {
  branch: string;
  folder: string;
  projects: PocTransferTarget[];
}

export interface PocTransferBody {
  project: string;
  repo?: string;
  note?: string;
}

export interface PocTransferred {
  pocId: number;
  runId: string;
  sessionId: string;
  dialogId: string;
  project: string;
  repo: string;
  branch: string;
  folder: string;
  /** What did not work out after the copy, such as files not attached to the conversation. */
  notes: string[];
}

export function pocTransferPath(pocId: number): string {
  return `${pocDetailPath(pocId)}/transfer`;
}

/** The projects the caller may hand the PoC to; a refusal throws with the server's sentence. */
export async function getPocTransferTargets(pocId: number, signal?: AbortSignal): Promise<PocTransferChoices> {
  const path = pocTransferPath(pocId);
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocTransferChoices>(res, path);
}

/** Hand the PoC over; a refusal throws with the server's sentence as its reason. */
export async function postPocTransfer(pocId: number, body: PocTransferBody, signal?: AbortSignal): Promise<PocTransferred> {
  const path = pocTransferPath(pocId);
  const res = await apiFetch(path, {
    method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body), signal,
  });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocTransferred>(res, path);
}

export interface PocRevisionRow {
  number: number;
  state: PocRevisionState | string;
  digest: string | null;
  rolloutState: PocRolloutState | null;
  rolloutAt: string | null;
  runId: string | null;
  commitSha: string | null;
  mayRollBack: boolean;
  current: boolean;
  /** 2026-12-01-7cfbc: when it was uploaded (ISO) and the stage it is blocked at ("code" | "image"). */
  uploadedAt?: string | null;
  blockedStage?: string | null;
  /** 2026-12-02-d5ff: after a follow without Argo CD, the address that answered (scheme://host); null when none did. */
  liveUrl?: string | null;
  /** 2026-12-02-765fe: its code scan and image scan, for the History marks and the Running line. */
  scans?: PocScanFacts | null;
  /** 2026-12-02-29a3b: who imported it, the files it changed against the next older revision with a manifest, and whether
   *  it is the first one with a manifest. */
  by?: string | null;
  changedFiles?: number | null;
  firstImport?: boolean;
}

export interface PocRevisionList {
  /** Newest first. */
  revisions: PocRevisionRow[];
}

export interface PocActBody {
  /** rollback: the revision to roll back to. */
  revision?: number;
  /** delete: the PoC's name, typed by the caller. */
  confirmName?: string;
  /** apply: omitted keeps the readiness; "tcp" is a TCP probe; a path starting with "/" an HTTP probe. */
  readiness?: string;
}

export interface PocActed {
  pocId: number;
  act: string;
  runId: string;
}

export function pocDetailPath(pocId: number): string {
  return `${POCS_PATH}/${encodeURIComponent(String(pocId))}`;
}

/** One PoC, or null on the empty 404 a foreign or missing PoC answers. */
export async function getPocDetail(pocId: number, signal?: AbortSignal): Promise<PocDetail | null> {
  const path = pocDetailPath(pocId);
  const res = await apiFetch(path, { signal });
  if (res.status === 404) return null;
  if (!res.ok) throw await refused(res, path);
  return readJson<PocDetail>(res, path);
}

/** A PoC's revisions newest first, or null on the empty 404. */
export async function getPocRevisions(pocId: number, signal?: AbortSignal): Promise<PocRevisionList | null> {
  const path = `${pocDetailPath(pocId)}/revisions`;
  const res = await apiFetch(path, { signal });
  if (res.status === 404) return null;
  if (!res.ok) throw await refused(res, path);
  return readJson<PocRevisionList>(res, path);
}

/** Start one act's run; a refusal throws with the server's sentence as its reason. */
export async function postPocAct(pocId: number, act: PocAct, body: PocActBody = {}, signal?: AbortSignal): Promise<PocActed> {
  const path = `${pocDetailPath(pocId)}/acts/${encodeURIComponent(act)}`;
  const res = await apiFetch(path, {
    method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body), signal,
  });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocActed>(res, path);
}

// 2026-11-23-c81ee: the owner saw the reminder — POST /api/pocs/{pocId}/reminders/seen always answers 204; the server
// records it only for the owner inside the window. Extend starts the poc-extend run and answers the new expiry; a
// refusal is one plain sentence (409 while a run is live or the PoC is deleted, 422 when the run refused).

export interface PocExtended {
  pocId: number;
  runId: string;
  /** ISO timestamp. */
  expiresAt: string;
  extensions: number;
}

/** Tell the server the reminder was seen; it answers 204 whatever it recorded. */
export async function postPocReminderSeen(pocId: number, signal?: AbortSignal): Promise<void> {
  const path = `${pocDetailPath(pocId)}/reminders/seen`;
  const res = await apiFetch(path, { method: "POST", signal });
  if (!res.ok) throw await refused(res, path);
}

/** Extend the PoC's lifetime; a refusal throws with the server's sentence as its reason. */
export async function postPocExtend(pocId: number, signal?: AbortSignal): Promise<PocExtended> {
  const path = `${pocDetailPath(pocId)}/acts/extend`;
  const res = await apiFetch(path, { method: "POST", signal });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocExtended>(res, path);
}

// 2026-12-01-b518c: a PoC's picture — read with the bearer token (never a public URL), replaced with the raw image as the
// body, removed. A refusal (400 kind, 413 size, 404 not the caller's) carries the server's sentence.

export function pocImagePath(pocId: number): string {
  return `${pocDetailPath(pocId)}/image`;
}

/** The picture's bytes at this version. */
export async function getPocImage(pocId: number, version: string, signal?: AbortSignal): Promise<Blob> {
  const path = `${pocImagePath(pocId)}?v=${encodeURIComponent(version)}`;
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await refused(res, path);
  return res.blob();
}

/** Gives the PoC this picture; answers its new version. */
export async function putPocImage(pocId: number, file: Blob, signal?: AbortSignal): Promise<{ imageVersion: string }> {
  const path = pocImagePath(pocId);
  const res = await apiFetch(path, { method: "PUT", body: file, headers: { "Content-Type": "application/octet-stream" }, signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<{ imageVersion: string }>(res, path);
}

/** Takes the picture away; the app icon shows again. */
export async function deletePocImage(pocId: number, signal?: AbortSignal): Promise<void> {
  const path = pocImagePath(pocId);
  const res = await apiFetch(path, { method: "DELETE", signal });
  if (!res.ok) throw await refused(res, path);
}

// 2026-12-01-b518d: a PoC's title and address. The address check answers whether an address is free for the caller on a
// target (a PoC's own address is free for it); the edits answer what was written — an address change of a deployed PoC
// names the poc-apply run that commits it.

export interface PocAddressCheck {
  available: boolean;
  reason: string | null;
  /** The host the address gives on the target, when it is free. */
  host: string | null;
}

export interface PocAddressChanged {
  address: string;
  host: string | null;
  applyRunId: string | null;
}

export async function checkPocAddress(target: string, address: string, pocId?: number, signal?: AbortSignal): Promise<PocAddressCheck> {
  const query = new URLSearchParams({ target, address, ...(pocId ? { pocId: String(pocId) } : {}) });
  const path = `${POCS_PATH}/address-check?${query.toString()}`;
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<PocAddressCheck>(res, path);
}

export async function putPocTitle(pocId: number, title: string, signal?: AbortSignal): Promise<void> {
  const path = `${pocDetailPath(pocId)}/title`;
  const res = await apiFetch(path, { method: "PUT", body: JSON.stringify({ title }), headers: { "Content-Type": "application/json" }, signal });
  if (!res.ok) throw await refused(res, path);
}

export async function putPocAddress(pocId: number, address: string, signal?: AbortSignal): Promise<PocAddressChanged> {
  const path = `${pocDetailPath(pocId)}/address`;
  const res = await apiFetch(path, { method: "PUT", body: JSON.stringify({ address }), headers: { "Content-Type": "application/json" }, signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<PocAddressChanged>(res, path);
}

// 2026-12-01-9351b: who makes a PoC — its owner and co-makers. The owner or pocs.admin adds and removes co-makers from the
// people the installation knows who hold the PoC maker grant; pocs.admin hands the PoC to a new owner (the former owner
// stays as co-maker). Each change answers the People panel as it now stands; a refusal throws with the server's sentence.
export interface PocCoMaker {
  id: number;
  name: string;
  isYou: boolean;
}

export interface PocMakers {
  ownerName: string;
  coMakers: PocCoMaker[];
  /** The owner or pocs.admin: adds and removes co-makers. */
  mayManage: boolean;
  /** pocs.admin: hands the PoC to someone else. */
  mayChangeOwner: boolean;
  youOwn: boolean;
}

export interface PocCandidate {
  subject: string;
  name: string;
  /** Already a co-maker: only an owner change applies. */
  isCoMaker: boolean;
}

export async function getPocMakerCandidates(pocId: number, signal?: AbortSignal): Promise<PocCandidate[]> {
  const path = `${pocDetailPath(pocId)}/makers/candidates`;
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return (await readJson<{ candidates: PocCandidate[] }>(res, path)).candidates;
}

export async function addPocMaker(pocId: number, subject: string, signal?: AbortSignal): Promise<PocMakers> {
  return sendMakers(`${pocDetailPath(pocId)}/makers`, "POST", { subject }, signal);
}

export async function removePocMaker(pocId: number, makerId: number, signal?: AbortSignal): Promise<PocMakers> {
  return sendMakers(`${pocDetailPath(pocId)}/makers/${encodeURIComponent(String(makerId))}`, "DELETE", undefined, signal);
}

export async function changePocOwner(pocId: number, subject: string, signal?: AbortSignal): Promise<PocMakers> {
  return sendMakers(`${pocDetailPath(pocId)}/owner`, "PUT", { subject }, signal);
}

async function sendMakers(path: string, method: string, body: object | undefined, signal?: AbortSignal): Promise<PocMakers> {
  const res = await apiFetch(path, {
    method, signal, ...(body ? { body: JSON.stringify(body), headers: { "Content-Type": "application/json" } } : {}),
  });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocMakers>(res, path);
}

"use client";

import Link from "next/link";
import { useState } from "react";
import { usePocsFeature } from "@/hooks/usePocsFeature";
import { useT } from "@/hooks/useT";
import { ApiResponseError } from "@/lib/apiResponse";
import type { T } from "@/lib/i18n/translate";
import {
  importPocUpload, uploadPocZip,
  type PocImportBody, type PocImportChoice, type PocImported, type PocTarget, type PocUpload, type PocVariableInput,
} from "@/lib/pocsApi";
import { runPath } from "@/lib/runPath";
import { pocDetailPagePath, pocRevisionPagePath } from "@/lib/pocRevisionPath";
import { useShellScope } from "@/hooks/useShellScope";
import { pocsUnavailable } from "../PocsHome";
import { AppChoice } from "./AppChoice";
import { ComparedPanel } from "./ComparedPanel";
import { DropZone } from "./DropZone";
import { ImportChecks } from "./ImportChecks";
import { MismatchAlert } from "./MismatchAlert";
import { AddressField } from "../naming/AddressField";
import { addressSlug } from "../naming/addressSlug";
import { TitleField } from "../naming/TitleField";
import { useAddressCheck } from "../naming/useAddressCheck";
import { PocVariablesTable, variablesToSend, withoutSecretValues } from "./PocVariablesTable";
import "@/styles/pocs.css";

// 2026-11-23-933db: /pocs/import — drop one ZIP, read what the server checked, say which app it is, and start the run
// that checks it again. A refusal is shown as the server worded it. Nothing is committed in this release.
// 2026-12-01-7cfbb: once started it leads to the PoC's own page; the generic run page only for a caller the whole shell
// is for.

export const POCS_PATH = "/pocs";

// 2026-12-01-7adea: with pocId (/pocs/import?poc={id}, from the PoC's own page) the same flow is bound to that PoC: the ZIP
// becomes its next revision — no app choice, no title or address; the server's different-app question still asks.

export function PocImport({ pocId }: { pocId?: number } = {}) {
  const t = useT();
  const { status, list, failed } = usePocsFeature();
  const bound = pocId !== undefined;
  return (
    <>
      <div className="poc-crumb">
        <Link href={POCS_PATH}>{t("pocs.title")}</Link> /{" "}
        {bound
          ? <><Link href={pocDetailPagePath(pocId)} data-testid="poc-import-back">{t("pocs.import.version.crumb")}</Link> / {t("pocs.import.version.title")}</>
          : t("pocs.import.crumb")}
      </div>
      <div className="m-head">
        <div>
          <h1>{bound ? t("pocs.import.version.title") : t("pocs.import.title")}</h1>
          <div className="msub">{bound ? t("pocs.import.version.sub") : t("pocs.import.sub")}</div>
        </div>
      </div>
      {status !== "on" || !list
        ? <div className="msub note" data-testid={`poc-import-${failed ? "failed" : status}`}>{pocsUnavailable(t, status, failed)}</div>
        : !list.mayImport
          ? <div className="msub note" data-testid="poc-import-may-not">{t("pocs.import.mayNot")}</div>
          : list.targets.length === 0
            ? <div className="msub note" data-testid="poc-import-no-target">{t("pocs.import.noTarget")}</div>
            : <PocImportFlow targets={list.targets} pocId={pocId} />}
    </>
  );
}

export function PocImportFlow({ targets, pocId }: { targets: PocTarget[]; pocId?: number }) {
  const t = useT();
  const full = useShellScope() === "full";
  const [target, setTarget] = useState(targets.length === 1 ? targets[0].name : "");
  const [busy, setBusy] = useState(false);
  const [upload, setUpload] = useState<PocUpload | null>(null);
  const [choice, setChoice] = useState<PocImportChoice>("new");
  // 2026-12-01-b518d: a new PoC's title and address; the address follows the title until the person edits it.
  const [title, setTitle] = useState("");
  const [address, setAddress] = useState("");
  const [addressEdited, setAddressEdited] = useState(false);
  const [confirmed, setConfirmed] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  const [variables, setVariables] = useState<PocVariableInput[]>([]);
  const [started, setStarted] = useState<{ imported: PocImported; name: string } | null>(null);
  const addressCheck = useAddressCheck(upload && choice === "new" ? upload.target : "", address);
  const bound = pocId !== undefined;

  const reset = () => {
    setUpload(null);
    setConfirmed(false);
    setRefusal(null);
  };

  const onFile = async (file: File) => {
    reset();
    setBusy(true);
    try {
      // A bound upload goes to the PoC's own target, which the server reads from the PoC.
      const answer = bound ? await uploadPocZip(file, undefined, pocId) : await uploadPocZip(file, targets.length > 1 ? target : undefined);
      setUpload(answer);
      setChoice(answer.match || bound ? "replace" : "new");
      setTitle(answer.proposedTitle);
      setAddress(answer.proposedAddress);
      setAddressEdited(false);
    } catch (err) {
      setRefusal(refusalText(t, err));
    } finally {
      setBusy(false);
    }
  };

  if (started) {
    return (
      <section className="poc-box poc-started" data-testid="poc-import-started">
        <h2>{t("pocs.import.started.title")}</h2>
        <p>{t("pocs.import.started.body", { name: started.name, revision: started.imported.revision })}</p>
        <div className="poc-bar">
          {/* 2026-12-02-29a3c: straight to the revision on its way, where its chain and scans are. */}
          <Link className="btn primary" href={pocRevisionPagePath(started.imported.pocId, started.imported.revision)} data-testid="poc-import-follow">
            {t("pocs.import.started.follow")} →
          </Link>
          {full && (
            <Link className="btn" href={runPath(started.imported.runId)} data-testid="poc-import-run">
              {t("pocs.import.started.run")} →
            </Link>
          )}
          <Link className="btn" href={POCS_PATH} data-testid="poc-import-list">{t("pocs.import.started.list")}</Link>
        </div>
      </section>
    );
  }

  const match = upload?.match ?? null;
  const asks = choice === "replace" && match?.verdict === "ask" && !confirmed;
  const named = title.trim() !== "" && address.trim() !== "" && addressCheck?.available !== false;
  const canStart = !!upload && !busy && !asks && (choice === "replace" ? !!match : named);

  const start = async () => {
    if (!upload) return;
    const body: PocImportBody = choice === "replace" && match
      ? { choice: "replace", target: upload.target, pocId: match.pocId, ...(confirmed ? { confirmed: true } : {}) }
      : { choice: "new", target: upload.target, title: title.trim(), address: address.trim() };
    const sent = variablesToSend(variables);
    if (sent.length > 0) body.variables = sent;
    setBusy(true);
    setRefusal(null);
    try {
      const imported = await importPocUpload(upload.uploadId, body);
      setStarted({ imported, name: body.choice === "replace" && match ? match.title ?? match.pocName : title.trim() });
    } catch (err) {
      setRefusal(refusalText(t, err));
      // A purged or foreign upload cannot be imported any more; the ZIP goes up again.
      if (err instanceof ApiResponseError && (err.status === 404 || err.status === 410)) setUpload(null);
    } finally {
      // 2026-11-23-933dg: a secret never stays in the form, whether Start was taken or refused.
      setVariables(withoutSecretValues);
      setBusy(false);
    }
  };

  return (
    <div className="poc-cols">
      <div className="poc-col-main">
        {/* Bound to a PoC no target is asked: the server takes the PoC's. */}
        <DropZone targets={bound ? [] : targets} target={target} onTarget={setTarget} upload={upload} busy={busy && !upload}
          onFile={(file) => void onFile(file)} onAnother={reset} />
        {refusal && <div className="poc-refusal" role="alert" data-testid="poc-import-refusal">{refusal}</div>}
        {upload && match && !bound && <AppChoice match={match} choice={choice} onChoice={setChoice} />}
        {upload && choice === "new" && (
          <>
            <TitleField id="poc-import-title" value={title} testId="poc-import-title"
              onChange={(next) => { setTitle(next); if (!addressEdited) setAddress(addressSlug(next)); }} />
            <AddressField id="poc-import-address" value={address} check={addressCheck}
              testId="poc-import-address" onChange={(next) => { setAddress(next); setAddressEdited(true); }} />
          </>
        )}
        {upload && match && choice === "replace" && <ComparedPanel match={match} port={upload.port} />}
        {upload && match && asks && (
          <MismatchAlert match={match} port={upload.port}
            onReplace={() => setConfirmed(true)}
            onNew={bound ? undefined : () => setChoice("new")}
            onAnother={reset} />
        )}
        {upload && match && choice === "replace" && confirmed && (
          <div className="poc-meta" data-testid="poc-import-confirmed">{t("pocs.import.mismatch.confirmed", { name: match.title ?? match.pocName })}</div>
        )}
        {upload && <PocVariablesTable rows={variables} onChange={setVariables} disabled={busy} />}
      </div>
      <div className="poc-col-side">
        {upload && <ImportChecks upload={upload} />}
        <section className="poc-box" data-testid="poc-import-next">
          <h2>{t("pocs.import.next.title")}</h2>
          <ol className="poc-next">
            <li>{t("pocs.import.next.run")}</li>
            <li>{t("pocs.import.next.scan")}</li>
            <li>{t("pocs.import.next.deploy")}</li>
          </ol>
        </section>
        <div className="poc-go">
          <button type="button" className="btn primary" disabled={!canStart} onClick={() => void start()}
            data-testid="poc-import-start">
            {busy && upload ? t("pocs.import.starting") : t("pocs.import.start")}
          </button>
          {upload && <span className="poc-meta">{t("pocs.import.targetMeta", { target: upload.target })}</span>}
        </div>
      </div>
    </div>
  );
}

/** The server's sentence as it came; a refusal that said nothing gets one plain line instead. */
function refusalText(t: T, err: unknown): string {
  if (err instanceof ApiResponseError) {
    if (err.reason) return err.reason;
    return err.status === 404 ? t("pocs.import.refused.notFound") : t("pocs.import.refused.unsaid", { status: err.status });
  }
  return t("pocs.import.refused.failed", { message: err instanceof Error ? err.message : String(err) });
}

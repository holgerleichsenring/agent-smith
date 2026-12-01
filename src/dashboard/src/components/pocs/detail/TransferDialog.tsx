"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useLanguage, useT } from "@/hooks/useT";
import { conversationHref } from "@/components/dialog/conversationHref";
import {
  getPocTransferTargets, postPocTransfer, type PocDetail, type PocTransferChoices, type PocTransferred,
} from "@/lib/pocsApi";
import { actRefusal } from "./actRefusal";
import { pocDate } from "../pocDate";

// 2026-12-01-bfd2b: the hand-over, inline in its card like the delete dialog. It reads the projects the admin may hand the
// PoC to, asks for the repo only when the project has several, takes an optional note, says what will happen, and after
// the server's 202 links the conversation it started. An earlier hand-over is named first; another one starts a new
// conversation.

type Load = { status: "loading" } | { status: "failed"; message: string } | { status: "ok"; choices: PocTransferChoices };

export function TransferDialog({ poc, onClose, onDone }: { poc: PocDetail; onClose: () => void; onDone: () => void }) {
  const t = useT();
  const language = useLanguage();
  const [load, setLoad] = useState<Load>({ status: "loading" });
  const [project, setProject] = useState("");
  const [repo, setRepo] = useState("");
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  const [done, setDone] = useState<PocTransferred | null>(null);

  useEffect(() => {
    const abort = new AbortController();
    getPocTransferTargets(poc.id, abort.signal)
      .then((choices) => setLoad({ status: "ok", choices }))
      .catch((err: unknown) => { if (!abort.signal.aborted) setLoad({ status: "failed", message: actRefusal(t, err) }); });
    return () => abort.abort();
  }, [poc.id, t]);

  const choices = load.status === "ok" ? load.choices : null;
  const repos = choices?.projects.find((p) => p.project === project)?.repos ?? [];
  const chosenRepo = repos.length === 1 ? repos[0] : repo;
  const ready = !!project && !!chosenRepo && !busy;
  const earlier = poc.transfers?.[0];

  const submit = async () => {
    setBusy(true);
    setRefusal(null);
    try {
      setDone(await postPocTransfer(poc.id, { project, repo: chosenRepo, note: note.trim() || undefined }));
      onDone();
    } catch (err) {
      setRefusal(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };

  if (done) return <TransferDone done={done} onClose={onClose} />;
  return (
    <section className="poc-box poc-transfer" role="dialog" aria-modal="false" aria-labelledby="poc-transfer-title"
      data-testid="poc-transfer-dialog">
      <h2 id="poc-transfer-title">{t("pocs.transfer.title")}</h2>
      {earlier && (
        <p className="poc-meta" data-testid="poc-transfer-already">
          {t("pocs.transfer.already", { project: earlier.project, date: pocDate(earlier.at, language) })}
        </p>
      )}
      {load.status === "loading" && <p className="poc-meta">{t("pocs.transfer.loading")}</p>}
      {load.status === "failed" && <div className="poc-refusal" role="alert" data-testid="poc-transfer-refusal">{load.message}</div>}
      {choices && choices.projects.length === 0 && <p className="poc-meta" data-testid="poc-transfer-none">{t("pocs.transfer.none")}</p>}
      {choices && choices.projects.length > 0 && (
        <>
          <label className="poc-meta" htmlFor="poc-transfer-project">{t("pocs.transfer.project")}</label>
          <div className="poc-field">
            <select id="poc-transfer-project" value={project} data-testid="poc-transfer-project"
              onChange={(e) => { setProject(e.target.value); setRepo(""); }}>
              <option value="">{t("pocs.transfer.pickProject")}</option>
              {choices.projects.map((p) => <option key={p.project} value={p.project}>{p.project}</option>)}
            </select>
          </div>
          {repos.length > 1 && (
            <>
              <label className="poc-meta" htmlFor="poc-transfer-repo">{t("pocs.transfer.repo")}</label>
              <div className="poc-field">
                <select id="poc-transfer-repo" value={repo} data-testid="poc-transfer-repo" onChange={(e) => setRepo(e.target.value)}>
                  <option value="">{t("pocs.transfer.pickRepo")}</option>
                  {repos.map((r) => <option key={r} value={r}>{r}</option>)}
                </select>
              </div>
            </>
          )}
          <label className="poc-meta" htmlFor="poc-transfer-note">{t("pocs.transfer.note")}</label>
          <div className="poc-field">
            <textarea id="poc-transfer-note" rows={3} value={note} data-testid="poc-transfer-note" onChange={(e) => setNote(e.target.value)} />
          </div>
          {project && chosenRepo && (
            <p data-testid="poc-transfer-summary">
              {t("pocs.transfer.summary", { folder: choices.folder, branch: choices.branch, repo: chosenRepo, project })}
            </p>
          )}
        </>
      )}
      {refusal && <div className="poc-refusal" role="alert" data-testid="poc-transfer-refusal">{refusal}</div>}
      <div className="poc-bar">
        <button type="button" className="btn primary" disabled={!ready} data-testid="poc-transfer-confirm" onClick={() => void submit()}>
          {busy ? t("pocs.transfer.busy") : t("pocs.transfer.confirm")}
        </button>
        <button type="button" className="btn" disabled={busy} data-testid="poc-transfer-cancel" onClick={onClose}>
          {t("pocs.transfer.cancel")}
        </button>
      </div>
    </section>
  );
}

function TransferDone({ done, onClose }: { done: PocTransferred; onClose: () => void }) {
  const t = useT();
  return (
    <section className="poc-box poc-transfer" role="status" data-testid="poc-transfer-done">
      <p>{t("pocs.transfer.done", { project: done.project, branch: done.branch })}</p>
      {done.notes.map((line) => <p key={line} className="poc-meta" data-testid="poc-transfer-note-line">{line}</p>)}
      <div className="poc-bar">
        <Link className="btn primary" href={conversationHref({ sessionId: done.sessionId, openDialogId: done.dialogId })}
          data-testid="poc-transfer-conversation">
          {t("pocs.transfer.openConversation")} →
        </Link>
        <button type="button" className="btn" data-testid="poc-transfer-close" onClick={onClose}>{t("pocs.transfer.close")}</button>
      </div>
    </section>
  );
}

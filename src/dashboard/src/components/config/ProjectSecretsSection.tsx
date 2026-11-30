"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { ApiResponseError } from "@/lib/apiResponse";
import { getProjectSecrets, putProjectSecrets, type ProjectSecretsChange, type ProjectSecretsWritten } from "@/lib/configApi";
import { useLacksPermission } from "@/hooks/useLacksPermission";
import { useT } from "@/hooks/useT";
import { runPath } from "@/lib/runPath";
import { projectSecretRows, type ProjectSecretRow } from "./projectSecretRows";
import { ProjectSecretRowView } from "./ProjectSecretRowView";
import { ProjectSecretAdd } from "./ProjectSecretAdd";

// 2026-11-30-9f35c: the Edit Project dialog's secrets tab. Each referenced and stored name with where its value comes
// from; set, replace and delete write AT ONCE through the project's secrets route (a project-secrets run), never with
// the dialog's Save, so a value never sits in the project draft. No value is ever read back or shown.

type Load = { status: "loading" } | { status: "failed"; message: string } | { status: "ok"; rows: ProjectSecretRow[] };

/** What a write left to say: the run's line, or the route's refusal, and a note (the installation value applies again). */
export interface ProjectSecretOutcome {
  written?: ProjectSecretsWritten;
  refusal?: string;
  note?: string;
}

/** Sends one change; answers whether it was written. */
export type ProjectSecretWrite = (change: ProjectSecretsChange, note?: string) => Promise<boolean>;

export function ProjectSecretsSection({ project, isNew }: { project: string; isNew: boolean }) {
  const t = useT();
  const lacksRead = useLacksPermission("secrets.read", project);
  const lacksWrite = useLacksPermission("secrets.write", project);
  if (isNew) return <p className="help" data-testid="project-secrets-save-first">{t("config.project.secrets.saveFirst")}</p>;
  if (lacksRead) return <p className="help" data-testid="project-secrets-no-read">{t("config.project.secrets.noRead", { project })}</p>;
  return <ProjectSecretsList project={project} mayWrite={!lacksWrite} />;
}

function ProjectSecretsList({ project, mayWrite }: { project: string; mayWrite: boolean }) {
  const t = useT();
  const [load, setLoad] = useState<Load>({ status: "loading" });
  const [outcome, setOutcome] = useState<ProjectSecretOutcome | null>(null);
  const [busy, setBusy] = useState(false);
  const read = useCallback(async (signal?: AbortSignal) => {
    try {
      const view = await getProjectSecrets(project, signal);
      if (!signal?.aborted) setLoad({ status: "ok", rows: projectSecretRows(view) });
    } catch (err: unknown) {
      if (!signal?.aborted) setLoad({ status: "failed", message: err instanceof Error ? err.message : String(err) });
    }
  }, [project]);
  useEffect(() => {
    const abort = new AbortController();
    void read(abort.signal);
    return () => abort.abort();
  }, [read]);

  const write: ProjectSecretWrite = async (change, note) => {
    setBusy(true);
    setOutcome(null);
    try {
      setOutcome({ written: await putProjectSecrets(project, change), note });
      return true;
    } catch (err: unknown) {
      setOutcome({ refusal: refusalOf(err) });
      return false;
    } finally {
      await read(); // re-read before the actions open again, so a second write never races the first one's list
      setBusy(false);
    }
  };

  if (load.status !== "ok")
    return (
      <>
        <p className="help" data-testid={`project-secrets-${load.status}`}>
          {load.status === "loading" ? t("config.project.secrets.loading") : t("config.project.secrets.failed", { message: load.message })}
        </p>
        <OutcomeLine outcome={outcome} />
      </>
    );
  return (
    <div className="flex flex-col gap-3" data-testid="project-secrets">
      <p className="help">{t("config.project.secrets.help")}</p>
      {load.rows.length === 0 && <p className="help" data-testid="project-secrets-empty">{t("config.project.secrets.empty")}</p>}
      <div className="psec-list">
        {load.rows.map((row) => <ProjectSecretRowView key={row.name} row={row} mayWrite={mayWrite} busy={busy} onWrite={write} />)}
      </div>
      {mayWrite && <ProjectSecretAdd busy={busy} onWrite={write} />}
      <OutcomeLine outcome={outcome} />
    </div>
  );
}

function OutcomeLine({ outcome }: { outcome: ProjectSecretOutcome | null }) {
  const t = useT();
  if (!outcome) return null;
  if (outcome.refusal) return <p className="help" role="alert" style={{ color: "var(--bad)" }} data-testid="project-secrets-refusal">{outcome.refusal}</p>;
  return (
    <p className="help" data-testid="project-secrets-written">
      <span>{outcome.written?.line}</span>{" "}
      {outcome.written?.runId && <Link className="psec-link" href={runPath(outcome.written.runId)} data-testid="project-secrets-run">{t("config.project.secrets.run")} →</Link>}
      {outcome.note && <span data-testid="project-secrets-note"> {outcome.note}</span>}
    </p>
  );
}

function refusalOf(err: unknown): string {
  if (err instanceof ApiResponseError && err.reason) return err.reason;
  return err instanceof Error ? err.message : String(err);
}

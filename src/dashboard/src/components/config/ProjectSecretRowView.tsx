"use client";

import Link from "next/link";
import { useState } from "react";
import { useDateLocale, useT } from "@/hooks/useT";
import type { ProjectSecretRow } from "./projectSecretRows";
import type { ProjectSecretWrite } from "./ProjectSecretsSection";

// 2026-11-30-9f35c: one name on the secrets tab — its source as "● word", whether it overrides the installation's value,
// who set the project's value and when, and the fields that reference it. Set on a missing, unreadable or
// installation-sourced name, Replace and Delete on a project value. The password field is never filled and is cleared
// after every write.

export function ProjectSecretRowView({ row, mayWrite, busy, onWrite }: {
  row: ProjectSecretRow;
  mayWrite: boolean;
  busy: boolean;
  onWrite: ProjectSecretWrite;
}) {
  const t = useT();
  const locale = useDateLocale();
  const [editing, setEditing] = useState(false);
  const [value, setValue] = useState("");
  const stored = row.setBy !== null;
  const store = async () => {
    const sent = value;
    setValue("");
    if (await onWrite({ set: [{ name: row.name, value: sent }] })) setEditing(false);
  };
  const remove = () =>
    void onWrite({ delete: [row.name] }, row.shadows ? t("config.project.secrets.installationApplies", { name: row.name }) : undefined);
  const id = `project-secret-${row.name}`;
  return (
    <div className="psec-row" data-testid={id} data-source={row.source}>
      <div className="psec-head">
        <span className="psec-name">{row.name}</span>
        <span className="psec-source" data-source={row.source} data-testid={`${id}-source`}>
          <span aria-hidden="true">●</span> {t(`config.project.secrets.source.${row.source}`)}
        </span>
        {row.shadows && row.source === "project" && <span className="psec-meta" data-testid={`${id}-overrides`}>{t("config.project.secrets.overrides")}</span>}
        {row.unused && <span className="psec-meta" data-testid={`${id}-unused`}>{t("config.project.secrets.unused")}</span>}
      </div>
      {stored && <span className="psec-meta">{t("config.project.secrets.setByAt", { by: row.setBy!, at: new Date(row.setAt!).toLocaleString(locale) })}</span>}
      {row.fields.length > 0 && <span className="psec-meta">{t("config.project.secrets.usedBy", { fields: row.fields.join(", ") })}</span>}
      {/* A new tab: the installation's secrets page is the studio's other section, and this dialog keeps its draft. */}
      {row.source === "installation" && (
        <Link className="psec-link" href="/config/secrets" target="_blank" rel="noreferrer" data-testid={`${id}-installation`}>
          {t("config.project.secrets.installationLink")}
        </Link>
      )}
      {mayWrite && (
        <div className="psec-acts">
          {editing ? (
            <>
              <input type="password" autoComplete="new-password" className="d-input mono max-w-md flex-1" value={value}
                aria-label={t("config.project.secrets.valueAria", { name: row.name })} placeholder={t("config.project.secrets.valuePlaceholder")}
                data-testid={`${id}-value`} onChange={(e) => setValue(e.target.value)} />
              <button type="button" className="btn" disabled={busy || value === ""} data-testid={`${id}-store`} onClick={() => void store()}>
                {t("config.project.secrets.store")}
              </button>
              <button type="button" className="btn" data-testid={`${id}-cancel`} onClick={() => { setEditing(false); setValue(""); }}>
                {t("config.project.secrets.cancel")}
              </button>
            </>
          ) : (
            <button type="button" className="btn" disabled={busy} data-testid={`${id}-edit`} onClick={() => setEditing(true)}>
              {t(stored ? "config.project.secrets.replace" : "config.project.secrets.set")}
            </button>
          )}
          {stored && !editing && (
            <button type="button" className="btn" disabled={busy} data-testid={`${id}-delete`} onClick={remove}>{t("config.project.secrets.delete")}</button>
          )}
        </div>
      )}
    </div>
  );
}

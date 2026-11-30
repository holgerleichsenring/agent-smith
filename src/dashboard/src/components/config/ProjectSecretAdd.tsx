"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import { NO_AUTOFILL } from "./formFields";
import type { ProjectSecretWrite } from "./ProjectSecretsSection";

// 2026-11-30-9f35c: a new name and its value, stored at once. The server holds the name rule (upper case, digits, '_')
// and says what is wrong; the value field is cleared whatever the answer.

export function ProjectSecretAdd({ busy, onWrite }: { busy: boolean; onWrite: ProjectSecretWrite }) {
  const t = useT();
  const [name, setName] = useState("");
  const [value, setValue] = useState("");
  const add = async () => {
    const sent = value;
    setValue("");
    if (await onWrite({ set: [{ name: name.trim(), value: sent }] })) setName("");
  };
  return (
    <fieldset className="field" data-testid="project-secret-add">
      <legend>{t("config.project.secrets.add")}</legend>
      <div className="psec-acts">
        <input {...NO_AUTOFILL} className="d-input mono" value={name} placeholder={t("config.project.secrets.namePlaceholder")}
          aria-label={t("config.project.secrets.nameAria")}
          data-testid="project-secret-add-name" onChange={(e) => setName(e.target.value.toUpperCase())} />
        <input type="password" autoComplete="new-password" className="d-input mono max-w-md flex-1" value={value}
          aria-label={t("config.project.secrets.valueAria", { name: name || t("config.project.secrets.namePlaceholder") })} placeholder={t("config.project.secrets.valuePlaceholder")}
          data-testid="project-secret-add-value" onChange={(e) => setValue(e.target.value)} />
        <button type="button" className="btn" disabled={busy || name.trim() === "" || value === ""} data-testid="project-secret-add-store"
          onClick={() => void add()}>
          {t("config.project.secrets.store")}
        </button>
      </div>
    </fieldset>
  );
}

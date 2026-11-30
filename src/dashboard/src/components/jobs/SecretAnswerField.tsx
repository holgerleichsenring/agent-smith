"use client";

import { useState } from "react";
import { ApiResponseError } from "@/lib/apiResponse";
import { putProjectSecrets } from "@/lib/configApi";
import { useLacksPermission } from "@/hooks/useLacksPermission";
import { useT } from "@/hooks/useT";

// 2026-11-30-9f35d: the answer to a question that asks for a project secret. The value goes to the project's secrets
// route (a project-secrets run) and is cleared at once; only once it is stored is the question answered, with "set",
// which the server replaces by its fixed text. A failed store answers nothing and shows the route's sentence. Without
// secrets.write in the project the card says who stores it and offers no field.

export function SecretAnswerField({ project, secretName, onStored }: {
  project: string;
  secretName: string;
  /** Sends the question's answer once the value is stored. */
  onStored: () => Promise<void> | void;
}) {
  const t = useT();
  const lacks = useLacksPermission("secrets.write", project);
  const [value, setValue] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  if (lacks) return <div className="qm" data-testid="secret-answer-who">{t("runs.question.secret.who", { project })}</div>;

  const store = async () => {
    const sent = value;
    setValue("");
    setBusy(true);
    setError(null);
    try {
      await putProjectSecrets(project, { set: [{ name: secretName, value: sent }] });
      await onStored();
    } catch (err: unknown) {
      setError(err instanceof ApiResponseError && err.reason ? err.reason : err instanceof Error ? err.message : String(err));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="n-answer" style={{ marginTop: 12, flexWrap: "wrap" }} data-testid="secret-answer">
      <input type="password" autoComplete="new-password" value={value} onChange={(e) => setValue(e.target.value)}
        aria-label={t("runs.question.secret.label", { name: secretName })}
        placeholder={`${t("runs.question.secret.label", { name: secretName })} — ${t("runs.question.secret.placeholder")}`}
        data-testid="secret-answer-input" />
      <button type="button" className="btn primary" disabled={busy || value === ""} data-testid="secret-answer-store"
        onClick={() => void store()}>
        {busy ? t("runs.question.secret.storing") : t("runs.question.secret.store")}
      </button>
      <div className="qm" style={{ flexBasis: "100%" }}>{t("runs.question.secret.note", { project })}</div>
      {error && <div className="qm" role="alert" style={{ color: "var(--bad)", flexBasis: "100%" }} data-testid="secret-answer-error">{error}</div>}
    </div>
  );
}

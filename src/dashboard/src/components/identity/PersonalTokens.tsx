"use client";

import { useCallback, useEffect, useState } from "react";
import type { IssuedPersonalToken, PersonalToken, PersonalTokenScope } from "@/lib/personalTokensApi";
import { PERSONAL_TOKEN_SCOPES, createToken, fetchOwnTokens, revokeOwnToken } from "@/lib/personalTokensApi";
import { NumberField, SelectField, TextField } from "@/components/config/formFields";
import type { TextKey } from "@/lib/i18n/translate";
import { TokenRows } from "./TokenRows";
import { useT } from "@/hooks/useT";

// 2026-11-29-6a82: the caller's own personal access tokens, on the one page every signed-in person holds. A new
// token's secret is shown here once, with a copy button, and dropped from state when the person is done with it.

const DEFAULT_DAYS = 30;

const SCOPE: Record<PersonalTokenScope, TextKey> = {
  read: "identity.tokens.scope.read",
  act: "identity.tokens.scope.act",
  admin: "identity.tokens.scope.admin",
};

export function PersonalTokens() {
  const t = useT();
  const [tokens, setTokens] = useState<PersonalToken[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [issued, setIssued] = useState<IssuedPersonalToken | null>(null);
  const [revoking, setRevoking] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      setTokens(await fetchOwnTokens());
    } catch (err) {
      setError(reason(err));
    }
  }, []);
  useEffect(() => void load(), [load]);

  const revoke = async (id: string) => {
    setRevoking(id);
    try {
      await revokeOwnToken(id);
      await load();
    } catch (err) {
      setError(reason(err));
    } finally {
      setRevoking(null);
    }
  };

  return (
    <section className="mt-8 space-y-3" data-testid="identity-tokens">
      <h2 className="text-sm font-semibold">{t("identity.tokens.title")}</h2>
      <p className="text-sm text-[var(--color-ink-mid)]">{t("identity.tokens.sub")}</p>
      {issued ? (
        <ShownOnce token={issued.token} onDone={() => setIssued(null)} />
      ) : (
        <CreateForm onIssued={(next) => { setIssued(next); void load(); }} onError={setError} />
      )}
      {error && <p className="warn" data-testid="identity-tokens-error" style={{ color: "var(--bad)" }}>{error}</p>}
      {tokens === null ? (
        <p className="text-sm text-[var(--color-ink-mid)]">{t("identity.tokens.loading")}</p>
      ) : (
        <TokenRows tokens={tokens} revoking={revoking} onRevoke={(id) => void revoke(id)} testId="identity-token-rows" />
      )}
    </section>
  );
}

function CreateForm({ onIssued, onError }: { onIssued: (issued: IssuedPersonalToken) => void; onError: (e: string | null) => void }) {
  const t = useT();
  const [label, setLabel] = useState("");
  const [scope, setScope] = useState<PersonalTokenScope>("read");
  const [days, setDays] = useState<number | undefined>(DEFAULT_DAYS);
  const [creating, setCreating] = useState(false);

  const create = async () => {
    setCreating(true);
    onError(null);
    try {
      onIssued(await createToken({ label, scope, days: days ?? 0 }));
      setLabel("");
    } catch (err) {
      onError(reason(err));
    } finally {
      setCreating(false);
    }
  };

  return (
    <div className="db" data-testid="identity-token-form">
      <TextField label={t("identity.tokens.label")} value={label} onChange={setLabel} help={t("identity.tokens.labelHelp")} testId="identity-token-label" />
      <SelectField
        label={t("identity.tokens.scope")}
        value={scope}
        onChange={(v) => setScope((v || "read") as PersonalTokenScope)}
        options={PERSONAL_TOKEN_SCOPES.map((s) => ({ value: s, label: t(SCOPE[s]) }))}
        testId="identity-token-scope"
      />
      <NumberField label={t("identity.tokens.days")} value={days} onChange={setDays} testId="identity-token-days" />
      <button type="button" className="btn primary" disabled={creating || label.trim() === ""} data-testid="identity-token-create" onClick={() => void create()}>
        {creating ? t("identity.tokens.creating") : t("identity.tokens.create")}
      </button>
    </div>
  );
}

function ShownOnce({ token, onDone }: { token: string; onDone: () => void }) {
  const t = useT();
  const [copied, setCopied] = useState(false);
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(token);
      setCopied(true);
    } catch (err) {
      console.debug("the clipboard refused the token; it stays on screen to copy by hand", err);
    }
  };
  return (
    <div className="space-y-2" data-testid="identity-token-issued">
      <p className="warn">{t("identity.tokens.shownOnce")}</p>
      <input className="mono w-full" readOnly value={token} data-testid="identity-token-secret" onFocus={(e) => e.target.select()} />
      <div className="flex gap-2">
        <button type="button" className="btn primary" data-testid="identity-token-copy" onClick={() => void copy()}>
          {copied ? t("identity.tokens.copied") : t("identity.tokens.copy")}
        </button>
        <button type="button" className="btn" data-testid="identity-token-done" onClick={onDone}>
          {t("identity.tokens.done")}
        </button>
      </div>
    </div>
  );
}

function reason(err: unknown): string {
  const stated = (err as { reason?: string | null }).reason;
  return stated ?? (err instanceof Error ? err.message : String(err));
}

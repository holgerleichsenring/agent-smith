"use client";

import { useCallback, useEffect, useState } from "react";
import type { AccessDocument } from "@/lib/accessApi";
import type { PersonalToken } from "@/lib/personalTokensApi";
import { fetchAllTokens, revokeAnyToken } from "@/lib/personalTokensApi";
import { NumberField } from "@/components/config/formFields";
import { TokenRows } from "@/components/identity/TokenRows";
import { useT } from "@/hooks/useT";

// 2026-11-29-6a82: every personal access token on this installation, each revocable, and the longest lifetime a new
// one may ask for. The max-days field is part of the access document, so it is saved with the studio's Save button
// like every other setting here; the list is read and revoked on its own routes.

export const DEFAULT_PERSONAL_TOKEN_MAX_DAYS = 90;

export function TokensPane({
  draft,
  onChange,
}: {
  draft: AccessDocument;
  onChange: (next: AccessDocument) => void;
}) {
  const t = useT();
  const [tokens, setTokens] = useState<PersonalToken[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [revoking, setRevoking] = useState<string | null>(null);
  const maxDays = draft.personalTokenMaxDays ?? DEFAULT_PERSONAL_TOKEN_MAX_DAYS;

  const load = useCallback(async () => {
    try {
      setTokens(await fetchAllTokens());
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    }
  }, []);
  useEffect(() => void load(), [load]);

  const revoke = async (id: string) => {
    setRevoking(id);
    try {
      await revokeAnyToken(id);
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setRevoking(null);
    }
  };

  return (
    <div className="db" data-testid="access-tokens">
      <NumberField
        label={t("access.tokens.maxDays")}
        value={maxDays}
        onChange={(v) => onChange({ ...draft, personalTokenMaxDays: v ?? maxDays })}
        testId="access-tokens-maxdays"
        help={t("access.tokens.maxDaysHelp")}
      />
      {error && <p className="warn" data-testid="access-tokens-error" style={{ color: "var(--bad)" }}>{error}</p>}
      {tokens === null ? (
        <p className="text-sm text-[var(--color-ink-mid)]">{t("identity.tokens.loading")}</p>
      ) : (
        <TokenRows tokens={tokens} showOwner revoking={revoking} onRevoke={(id) => void revoke(id)} testId="access-token-rows" />
      )}
    </div>
  );
}

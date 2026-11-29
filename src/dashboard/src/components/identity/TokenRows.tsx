"use client";

import type { PersonalToken } from "@/lib/personalTokensApi";
import { tokenState } from "@/lib/personalTokensApi";
import type { TextKey } from "@/lib/i18n/translate";
import { useDateLocale, useT } from "@/hooks/useT";

// 2026-11-29-6a82: one table of personal tokens, for the identity page (the caller's own) and the Access studio's
// Tokens pane (everyone's, with the owner column). A token that still authenticates offers Revoke.

export function TokenRows({
  tokens,
  showOwner,
  revoking,
  onRevoke,
  testId,
}: {
  tokens: PersonalToken[];
  showOwner?: boolean;
  revoking: string | null;
  onRevoke: (id: string) => void;
  testId: string;
}) {
  const t = useT();
  const locale = useDateLocale();
  const when = (at: string | null) => (at ? new Date(at).toLocaleString(locale) : t("identity.tokens.never"));
  if (tokens.length === 0) return <p className="text-sm text-[var(--color-ink-mid)]">{t("identity.tokens.none")}</p>;
  return (
    <table className="w-full text-sm" data-testid={testId}>
      <thead>
        <tr className="text-left text-[var(--color-ink-mid)]">
          <th>{t("identity.tokens.col.label")}</th>
          {showOwner && <th>{t("identity.tokens.col.owner")}</th>}
          <th>{t("identity.tokens.col.scope")}</th>
          <th>{t("identity.tokens.col.expires")}</th>
          <th>{t("identity.tokens.col.lastUsed")}</th>
          <th>{t("identity.tokens.col.state")}</th>
          <th />
        </tr>
      </thead>
      <tbody>
        {tokens.map((token) => {
          const state = tokenState(token);
          return (
            <tr key={token.id} data-testid={`token-row-${token.id}`}>
              <td>{token.label}</td>
              {showOwner && <td className="font-mono">{token.ownerName}</td>}
              <td className="font-mono">{token.scope}</td>
              <td>{when(token.expires)}</td>
              <td>{when(token.lastUsed)}</td>
              <td data-testid={`token-state-${token.id}`}>{t(STATE[state])}</td>
              <td>
                {state === "active" && (
                  <button
                    type="button"
                    className="btn"
                    disabled={revoking === token.id}
                    data-testid={`token-revoke-${token.id}`}
                    onClick={() => onRevoke(token.id)}
                  >
                    {t("identity.tokens.revoke")}
                  </button>
                )}
              </td>
            </tr>
          );
        })}
      </tbody>
    </table>
  );
}

const STATE: Record<ReturnType<typeof tokenState>, TextKey> = {
  active: "identity.tokens.state.active",
  revoked: "identity.tokens.state.revoked",
  expired: "identity.tokens.state.expired",
  retired: "identity.tokens.state.retired",
};

// 2026-11-29-6a82: personal access tokens. A person lists, creates and revokes their own on the identity page; an
// administrator lists and revokes every token in the Access studio. The secret arrives in the create answer and in
// no other response — this client hands it to the page once and keeps it nowhere.

import { apiFetch, getJson, refused, sendJson } from "@/lib/apiResponse";

/** The three scopes: the reader bundle, the operator bundle, the whole catalog — each no more than the owner holds. */
export type PersonalTokenScope = "read" | "act" | "admin";

export const PERSONAL_TOKEN_SCOPES: readonly PersonalTokenScope[] = ["read", "act", "admin"];

export interface PersonalToken {
  id: string;
  ownerSubject: string;
  ownerName: string;
  label: string;
  scope: string;
  created: string;
  expires: string;
  lastUsed: string | null;
  revokedAt: string | null;
  revokedBy: string | null;
  /** Issued under a master key the server holds no longer, so it is refused. */
  retiredKey: boolean;
}

export interface IssuedPersonalToken {
  /** The whole token — shown once. */
  token: string;
  record: PersonalToken;
}

export interface PersonalTokenRequest {
  label: string;
  scope: PersonalTokenScope;
  days: number;
}

const OWN = "/api/identity/tokens";
const ALL = "/api/access/tokens";

export function fetchOwnTokens(signal?: AbortSignal): Promise<PersonalToken[]> {
  return getJson<PersonalToken[]>(OWN, signal);
}

export function createToken(request: PersonalTokenRequest): Promise<IssuedPersonalToken> {
  return sendJson<IssuedPersonalToken>("POST", OWN, request);
}

export function revokeOwnToken(id: string): Promise<void> {
  return revoke(`${OWN}/${encodeURIComponent(id)}`);
}

export function fetchAllTokens(signal?: AbortSignal): Promise<PersonalToken[]> {
  return getJson<PersonalToken[]>(ALL, signal);
}

export function revokeAnyToken(id: string): Promise<void> {
  return revoke(`${ALL}/${encodeURIComponent(id)}`);
}

async function revoke(path: string): Promise<void> {
  const res = await apiFetch(path, { method: "DELETE" });
  if (!res.ok) throw await refused(res, path);
}

/** Whether a token still authenticates, as far as its row says. */
export function tokenState(token: PersonalToken, now: Date = new Date()): "active" | "revoked" | "expired" | "retired" {
  if (token.revokedAt) return "revoked";
  if (token.retiredKey) return "retired";
  return new Date(token.expires) <= now ? "expired" : "active";
}

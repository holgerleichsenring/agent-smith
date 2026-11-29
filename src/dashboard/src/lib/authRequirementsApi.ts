// 2026-08-25-4530: the server's half of "is this installation configured". The
// dashboard holds the other half in its runtime settings and is the only place
// that holds both — the server never learns what the browser was given, and the
// browser never learns what the server demands, so neither can diagnose a
// half-configured installation alone.
//
// The route is anonymous, which is the point rather than a concession: a caller
// with no token is exactly the one who needs this answer.

import { getJson } from "@/lib/apiResponse";

export interface AuthRequirements {
  /** What the server DOES, not what its switch says — enforcement with no
   *  authority configured refuses nobody, and reports false here. */
  enforced: boolean;
  /** The issuer tokens are validated against. Null when none is configured. */
  authority: string | null;
  audience: string | null;
  /** 2026-08-25-1806: which check refused THIS request's token, out of the server's
   *  closed vocabulary — null when none was presented, or when it was accepted. It is
   *  read here rather than off /api/identity because an enforcing server answers that
   *  route 401 to exactly the caller whose token it rejected. */
  tokenRefusal: TokenRefusal | null;
  /** 2026-09-14-c72e: the audience the REFUSED token carried, read from this caller's own
   *  bearer and unverified — what they presented, never a fact about them. Null when nothing
   *  was refused, or when what arrived could not be decoded. The three below are the other
   *  half of the comparison: the refusal vocabulary names the check that failed, and these
   *  name the value that failed it. */
  presentedAudience: string | null;
  presentedIssuer: string | null;
  presentedTokenVersion: string | null;
}

/** The server's closed refusal vocabulary. An unknown value renders as the generic one. */
export type TokenRefusal =
  | "expired"
  | "not_yet_valid"
  | "audience"
  | "issuer"
  | "signature"
  | "malformed"
  | "rejected"
  // 2026-11-29-6a82: a personal access token's refusals.
  | "personal_token_unknown"
  | "personal_token_secret"
  | "personal_token_revoked"
  | "personal_token_expired"
  | "personal_token_retired_key";

export async function fetchAuthRequirements(signal?: AbortSignal): Promise<AuthRequirements> {
  return getJson<AuthRequirements>("/api/auth/requirements", signal);
}

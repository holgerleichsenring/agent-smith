import type { CallerIdentity } from "@/lib/identityApi";
import { isPocOnly } from "@/lib/pocAccess";

// 2026-12-01-7cfba: how much of the product the shell offers this caller. full is everything (the server decides, as
// before); none is a signed-in caller an administrator has not given access yet; pending is not known yet, so the
// routes render nothing rather than a page that would flash and load for a caller who may not see it.
//
// 2026-12-01-7cfbb: pocs is a PoC-only caller (isPocOnly), whose shell is the PoCs area alone.
//
// Only an enforcing server makes a caller's grants matter: without enforcement nothing is checked, so 'no access' would
// be false and the scope is full.

export type ShellScope = "full" | "pocs" | "none" | "pending";

export const IDENTITY_READ = "identity.read";

export interface ShellScopeInput {
  /** The silent sign-in frame renders nothing of its own and reads nothing. */
  silentFrame: boolean;
  /** An authority is configured for this dashboard. */
  authority: boolean;
  /** This tab's unprompted sign-in attempt has finished. */
  settled: boolean;
  tokenHeld: boolean;
  /** The server's answer whether it enforces sign-in; null while unread or unreachable. */
  enforced: boolean | null;
  /** The identity read landed, was refused or failed. */
  identityAnswered: boolean;
  identity: CallerIdentity | null;
}

/** True when the identity holds nothing but identity.read and no project grant. */
export function holdsNothing(identity: CallerIdentity | null): boolean {
  if (!identity || !identity.authenticated) return false;
  if (identity.permissions.some((permission) => permission !== IDENTITY_READ)) return false;
  return Object.values(identity.projectPermissions ?? {}).every((granted) => granted.length === 0);
}

export function shellScope(input: ShellScopeInput): ShellScope {
  if (input.silentFrame || !input.authority) return "full";
  if (!input.settled) return "pending";
  if (!input.tokenHeld) return "full";
  if (!input.identityAnswered) return "pending";
  if (input.enforced !== true || !input.identity) return "full";
  if (holdsNothing(input.identity)) return "none";
  return isPocOnly(input.identity) ? "pocs" : "full";
}

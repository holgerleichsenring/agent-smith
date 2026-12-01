import { describe, expect, it } from "vitest";
import type { CallerIdentity } from "@/lib/identityApi";
import { holdsNothing, shellScope, type ShellScopeInput } from "../shellScope";

// 2026-12-01-7cfba: how much of the product the shell offers, from the sign-in state and the identity read.

function identity(permissions: string[], projectPermissions?: Record<string, string[]>): CallerIdentity {
  return {
    authenticated: true, subject: "ada", issuer: "i", roleClaim: "roles", groupClaim: "groups",
    roleClaimValues: [], groupClaimValues: [], roles: [], permissions, findings: [], projectPermissions,
  };
}

const nobody = identity(["identity.read"]);

function input(over: Partial<ShellScopeInput>): ShellScopeInput {
  return {
    silentFrame: false, authority: true, settled: true, tokenHeld: true, enforced: true,
    identityAnswered: true, identity: nobody, ...over,
  };
}

describe("shellScope", () => {
  it("shellScope_HoldsNothingOnAnEnforcingServer_IsNone", () => {
    expect(shellScope(input({}))).toBe("none");
  });

  it("shellScope_NotEnforcedOrNoAuthority_IsFull", () => {
    expect(shellScope(input({ enforced: false }))).toBe("full");
    expect(shellScope(input({ enforced: null }))).toBe("full");
    expect(shellScope(input({ authority: false, settled: false }))).toBe("full");
  });

  it("shellScope_SignInNotSettledOrIdentityUnread_IsPending", () => {
    expect(shellScope(input({ settled: false }))).toBe("pending");
    expect(shellScope(input({ identityAnswered: false, identity: null }))).toBe("pending");
  });

  it("shellScope_SettledWithoutToken_IsFull", () => {
    expect(shellScope(input({ tokenHeld: false, identity: null }))).toBe("full");
  });

  it("shellScope_RefusedOrFailedRead_IsFull", () => {
    expect(shellScope(input({ identityAnswered: true, identity: null }))).toBe("full");
  });

  it("shellScope_SilentFrame_IsFull", () => {
    expect(shellScope(input({ silentFrame: true, settled: false }))).toBe("full");
  });

  it("shellScope_OperatorOrProjectGrant_IsFull", () => {
    expect(shellScope(input({ identity: identity(["identity.read", "runs.read"]) }))).toBe("full");
    expect(shellScope(input({ identity: identity(["identity.read"], { billing: ["runs.read"] }) }))).toBe("full");
  });

  it("holdsNothing_AnonymousOrNull_IsFalse", () => {
    expect(holdsNothing(null)).toBe(false);
    expect(holdsNothing({ ...nobody, authenticated: false })).toBe(false);
    expect(holdsNothing(identity(["identity.read"], { billing: [] }))).toBe(true);
  });

  // 2026-12-01-7cfbb
  it("shellScope_PocOnlyIdentity_IsPocs", () => {
    expect(shellScope(input({ identity: identity(["identity.read", "pocs.read", "pocs.write"], { "poc-ada": ["runs.read"] }) })))
      .toBe("pocs");
  });
});

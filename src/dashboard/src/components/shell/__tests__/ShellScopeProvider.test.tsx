import { act, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { CallerIdentity } from "@/lib/identityApi";
import type { CallerIdentityState } from "@/hooks/useCallerIdentity";

// 2026-12-01-7cfba: the scope is worked out once; a token renewal keeps the answer this tab already had.

const tab = vi.hoisted(() => ({ token: "t1" as string | null, read: null as unknown as CallerIdentityState }));
vi.mock("@/hooks/useAccessToken", () => ({ useAccessToken: () => tab.token }));
vi.mock("@/hooks/useSignInSettled", () => ({ useSignInSettled: () => true }));
vi.mock("@/hooks/useAuthRequirements", () => ({ useAuthRequirements: () => ({ enforced: true }) }));
vi.mock("@/hooks/useCallerIdentity", () => ({ useCallerIdentity: () => tab.read }));
vi.mock("@/lib/runtimeSettings/RuntimeSettingsProvider", () => ({
  useRuntimeSettings: () => ({ auth: { authority: "https://login.example/tenant" } }),
}));

import { ShellScopeProvider } from "../ShellScopeProvider";
import { useShellScope } from "@/hooks/useShellScope";

const operator: CallerIdentity = {
  authenticated: true, subject: "ada", issuer: "i", roleClaim: "roles", groupClaim: "groups",
  roleClaimValues: [], groupClaimValues: [], roles: ["operator"], permissions: ["identity.read", "runs.read"], findings: [],
};

const answered = (identity: CallerIdentity | null): CallerIdentityState =>
  ({ identity, refusal: null, failure: null, loading: false });

function Probe() {
  return <p data-testid="scope">{useShellScope()}</p>;
}

function renderProvider() {
  return render(<ShellScopeProvider><Probe /></ShellScopeProvider>);
}

describe("ShellScopeProvider", () => {
  beforeEach(() => {
    tab.token = "t1";
    tab.read = answered(null);
  });

  it("ShellScopeProvider_BeforeTheFirstAnswer_IsPending", () => {
    renderProvider();
    expect(screen.getByTestId("scope")).toHaveTextContent("pending");
  });

  it("ShellScopeProvider_TokenRenewal_KeepsTheLastAnswer", () => {
    tab.read = answered(operator);
    const view = renderProvider();
    expect(screen.getByTestId("scope")).toHaveTextContent("full");
    tab.token = "t2";
    tab.read = answered(null);
    act(() => view.rerender(<ShellScopeProvider><Probe /></ShellScopeProvider>));
    expect(screen.getByTestId("scope")).toHaveTextContent("full");
  });

  it("useShellScope_WithoutAProvider_IsFull", () => {
    render(<Probe />);
    expect(screen.getByTestId("scope")).toHaveTextContent("full");
  });
});

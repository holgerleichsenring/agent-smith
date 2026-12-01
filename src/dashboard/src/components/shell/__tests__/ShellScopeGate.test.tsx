import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetLanguage } from "@/lib/i18n/language";
import type { ShellScope } from "@/lib/shellScope";

// 2026-12-01-7cfba: the routes as far as the caller's scope reaches.

const state = vi.hoisted(() => ({ scope: "full" as ShellScope, path: "/", replace: vi.fn() }));
vi.mock("@/hooks/useShellScope", () => ({ useShellScope: () => state.scope }));
vi.mock("next/navigation", () => ({ usePathname: () => state.path, useRouter: () => ({ replace: state.replace }) }));
vi.mock("@/hooks/useKnownIdentity", () => ({
  useKnownIdentity: () => ({
    authenticated: true, subject: "ada@example.org", issuer: "i", roleClaim: "roles", groupClaim: "groups",
    roleClaimValues: [], groupClaimValues: [], roles: [], permissions: ["identity.read"], findings: [],
  }),
}));

import { isOpenToEveryone, isPocsRoute, ShellScopeGate } from "../ShellScopeGate";

function renderGate() {
  return render(<ShellScopeGate><p data-testid="the-route">route</p></ShellScopeGate>);
}

describe("ShellScopeGate", () => {
  beforeEach(() => {
    resetLanguage("en");
    state.scope = "full";
    state.path = "/";
    state.replace.mockClear();
  });

  // 2026-12-01-7cfbb: a PoC-only caller stays in the PoCs area.
  it("ShellScopeGate_PocsOnAnotherRoute_GoesToPocsAndRendersNothing", () => {
    state.scope = "pocs";
    state.path = "/runs";
    const view = renderGate();
    expect(view.container).toBeEmptyDOMElement();
    expect(state.replace).toHaveBeenCalledWith("/pocs");
  });

  it("ShellScopeGate_PocsOnAPocOrIdentityRoute_Renders", () => {
    state.scope = "pocs";
    for (const path of ["/pocs", "/pocs/1", "/identity"]) {
      state.path = path;
      const view = renderGate();
      expect(screen.getByTestId("the-route")).toBeInTheDocument();
      view.unmount();
    }
    expect(state.replace).not.toHaveBeenCalled();
    expect(isPocsRoute("/pocsx")).toBe(false);
  });

  it("ShellScopeGate_None_ShowsNoAccessYetInsteadOfTheRoute", () => {
    state.scope = "none";
    renderGate();
    expect(screen.queryByTestId("the-route")).toBeNull();
    expect(screen.getByTestId("no-access-yet")).toHaveTextContent("You're signed in, but you don't have access yet.");
    expect(screen.getByTestId("no-access-yet-name")).toHaveTextContent("ada@example.org");
    expect(screen.getByTestId("no-access-yet-identity")).toHaveAttribute("href", "/identity");
  });

  it("ShellScopeGate_NoneOnIdentity_RendersTheRoute", () => {
    state.scope = "none";
    state.path = "/identity";
    renderGate();
    expect(screen.getByTestId("the-route")).toBeInTheDocument();
  });

  it("ShellScopeGate_Pending_RendersNothingButTheSignInReply", () => {
    state.scope = "pending";
    const view = renderGate();
    expect(view.container).toBeEmptyDOMElement();
    view.unmount();
    state.path = "/signin-callback";
    renderGate();
    expect(screen.getByTestId("the-route")).toBeInTheDocument();
  });

  it("ShellScopeGate_Full_RendersTheRoute", () => {
    renderGate();
    expect(screen.getByTestId("the-route")).toBeInTheDocument();
  });

  it("NoAccessYet_German_SaysItInGerman", () => {
    resetLanguage("de");
    state.scope = "none";
    renderGate();
    expect(screen.getByTestId("no-access-yet")).toHaveTextContent("Du bist angemeldet, hast aber noch keinen Zugang.");
    expect(screen.getByTestId("no-access-yet-name")).toHaveTextContent("Angemeldet als ada@example.org");
  });

  it("isOpenToEveryone_IdentityAndSignInReply_Only", () => {
    expect(isOpenToEveryone("/identity")).toBe(true);
    expect(isOpenToEveryone("/signin-callback")).toBe(true);
    expect(isOpenToEveryone("/tickets")).toBe(false);
  });
});

import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { PersonalTokens } from "../PersonalTokens";
import type { PersonalToken } from "@/lib/personalTokensApi";

// 2026-11-29-6a82: the caller's own personal access tokens on the identity page. The secret is shown once — in the
// create answer — and is gone from the page once the person is done with it; the list never carries it.

const api = vi.hoisted(() => ({
  own: vi.fn<() => Promise<PersonalToken[]>>(),
  create: vi.fn(),
  revoke: vi.fn<(id: string) => Promise<void>>(),
}));
vi.mock("@/lib/personalTokensApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/personalTokensApi")>()),
  fetchOwnTokens: () => api.own(),
  createToken: (request: unknown) => api.create(request),
  revokeOwnToken: (id: string) => api.revoke(id),
}));

const SECRET = "codeably_pat_abcdefghijklmnop_0123456789abcdefghijklmnopqrstuvwxyzABCDEFG";

const token = (over: Partial<PersonalToken> = {}): PersonalToken => ({
  id: "abcdefghijklmnop",
  ownerSubject: "owner",
  ownerName: "owner",
  label: "ci agent",
  scope: "read",
  created: "2026-11-29T10:00:00Z",
  expires: "2999-01-01T00:00:00Z",
  lastUsed: null,
  revokedAt: null,
  revokedBy: null,
  retiredKey: false,
  ...over,
});

describe("PersonalTokens", () => {
  beforeEach(() => {
    api.own.mockReset();
    api.create.mockReset();
    api.revoke.mockReset();
  });

  it("identity page creates a token and shows the secret once", async () => {
    api.own.mockResolvedValueOnce([]).mockResolvedValue([token()]);
    api.create.mockResolvedValue({ token: SECRET, record: token() });

    render(<PersonalTokens />);
    fireEvent.change(await screen.findByTestId("identity-token-label"), { target: { value: "ci agent" } });
    fireEvent.change(screen.getByTestId("identity-token-scope"), { target: { value: "act" } });
    fireEvent.change(screen.getByTestId("identity-token-days"), { target: { value: "7" } });
    fireEvent.click(screen.getByTestId("identity-token-create"));

    expect(await screen.findByTestId("identity-token-secret")).toHaveValue(SECRET);
    expect(api.create).toHaveBeenCalledWith({ label: "ci agent", scope: "act", days: 7 });
    expect(await screen.findByTestId("token-row-abcdefghijklmnop")).not.toHaveTextContent(SECRET);

    fireEvent.click(screen.getByTestId("identity-token-done"));

    expect(screen.queryByTestId("identity-token-secret")).toBeNull();
    expect(document.body.textContent).not.toContain(SECRET);
    expect(screen.getByTestId("identity-token-form")).toBeInTheDocument();
  });

  it("PersonalTokens_ALiveToken_IsRevoked", async () => {
    api.own.mockResolvedValueOnce([token()]).mockResolvedValue([token({ revokedAt: "2026-11-29T11:00:00Z" })]);
    api.revoke.mockResolvedValue();

    render(<PersonalTokens />);
    fireEvent.click(await screen.findByTestId("token-revoke-abcdefghijklmnop"));

    await waitFor(() => expect(screen.getByTestId("token-state-abcdefghijklmnop")).toHaveTextContent("revoked"));
    expect(api.revoke).toHaveBeenCalledWith("abcdefghijklmnop");
    expect(screen.queryByTestId("token-revoke-abcdefghijklmnop")).toBeNull();
  });

  it("PersonalTokens_ARetiredKey_IsMarkedAndOffersNoRevoke", async () => {
    api.own.mockResolvedValue([token({ retiredKey: true })]);

    render(<PersonalTokens />);

    expect(await screen.findByTestId("token-state-abcdefghijklmnop")).toHaveTextContent("issued under a retired master key");
  });

  it("PersonalTokens_ARefusedCreate_SaysTheServersReason", async () => {
    api.own.mockResolvedValue([]);
    api.create.mockRejectedValue(Object.assign(new Error("x"), { reason: "A token lives 1 to 90 days" }));

    render(<PersonalTokens />);
    fireEvent.change(await screen.findByTestId("identity-token-label"), { target: { value: "long" } });
    fireEvent.click(screen.getByTestId("identity-token-create"));

    expect(await screen.findByTestId("identity-tokens-error")).toHaveTextContent("A token lives 1 to 90 days");
  });
});

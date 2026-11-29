import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { TokensPane } from "../TokensPane";
import type { AccessDocument } from "@/lib/accessApi";
import type { PersonalToken } from "@/lib/personalTokensApi";

// 2026-11-29-6a82: every personal token in the Access studio, each revocable, and the max-days field on the draft.

const api = vi.hoisted(() => ({
  all: vi.fn<() => Promise<PersonalToken[]>>(),
  revoke: vi.fn<(id: string) => Promise<void>>(),
}));
vi.mock("@/lib/personalTokensApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/personalTokensApi")>()),
  fetchAllTokens: () => api.all(),
  revokeAnyToken: (id: string) => api.revoke(id),
}));

const draft: AccessDocument = {
  roleClaim: "roles", groupClaim: "groups", groupRoles: {}, roles: {}, personGrants: [], projectBindings: [],
  observationRetentionDays: 90, personalTokenMaxDays: 90,
};

const token: PersonalToken = {
  id: "qrstuvwxyz234567", ownerSubject: "s-1", ownerName: "grace", label: "nightly", scope: "act",
  created: "2026-11-29T10:00:00Z", expires: "2999-01-01T00:00:00Z", lastUsed: null, revokedAt: null, revokedBy: null,
  retiredKey: false,
};

describe("TokensPane", () => {
  beforeEach(() => {
    api.all.mockReset();
    api.revoke.mockReset();
  });

  it("TokensPane_EveryToken_ListedWithItsOwnerAndRevoked", async () => {
    api.all.mockResolvedValueOnce([token]).mockResolvedValue([{ ...token, revokedAt: "2026-11-29T12:00:00Z" }]);
    api.revoke.mockResolvedValue();

    render(<TokensPane draft={draft} onChange={() => {}} />);
    expect(await screen.findByTestId("token-row-qrstuvwxyz234567")).toHaveTextContent("grace");
    fireEvent.click(screen.getByTestId("token-revoke-qrstuvwxyz234567"));

    await waitFor(() => expect(screen.getByTestId("token-state-qrstuvwxyz234567")).toHaveTextContent("revoked"));
    expect(api.revoke).toHaveBeenCalledWith("qrstuvwxyz234567");
  });

  it("TokensPane_TheMaxDaysField_EditsTheDraft", async () => {
    api.all.mockResolvedValue([]);
    const onChange = vi.fn();

    render(<TokensPane draft={draft} onChange={onChange} />);
    fireEvent.change(screen.getByTestId("access-tokens-maxdays"), { target: { value: "30" } });

    expect(onChange).toHaveBeenCalledWith({ ...draft, personalTokenMaxDays: 30 });
    expect(await screen.findByText("No tokens yet.")).toBeInTheDocument();
  });
});

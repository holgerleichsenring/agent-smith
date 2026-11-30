import { describe, it, expect, vi, beforeEach, afterEach } from "vitest";
import { render, screen, fireEvent, waitFor } from "@testing-library/react";
import { MachineIdentityFields } from "../MachineIdentityFields";
import { ProjectForm } from "../ProjectForm";
import { withProjectSecrets } from "../useProjectSecretNames";
import type { ConfigCatalog } from "../useConfigCatalog";
import { getProjectSecrets, putProjectSecrets } from "@/lib/configApi";

// 2026-11-30-9f35c: the machine tab's auth picker offers the project's stored names beside the catalog's, each once; and
// the project secrets client reads the route's answer and keeps a text/plain refusal as its reason.

vi.mock("@/hooks/useLacksPermission", () => ({ useLacksPermission: () => false }));
vi.mock("@/lib/auth/session", () => ({ currentAccessToken: async () => null }));

function answer(body: string, status: number): Response {
  return {
    ok: status >= 200 && status < 300, status, text: async () => body, json: async () => JSON.parse(body),
    headers: { get: () => (status === 200 ? "application/json" : "text/plain; charset=utf-8") },
  } as unknown as Response;
}

const catalog: ConfigCatalog = {
  agents: [], trackers: [], connections: [], repos: [], projects: [], "mcp-servers": [], "design-sources": [],
  secrets: [{ id: "github_token" }],
};

describe("MachineIdentityFields", () => {
  const fetchMock = vi.fn();
  beforeEach(() => { fetchMock.mockReset(); vi.stubGlobal("fetch", fetchMock); });
  afterEach(() => vi.unstubAllGlobals());

  it("MachineIdentityFields_AuthPicker_OffersTheProjectsStoredNames", () => {
    const secrets = withProjectSecrets([{ id: "github_token" }, { id: "BOT_KEY" }], ["BOT_KEY", "APP_PRIVATE_KEY"]);

    render(<MachineIdentityFields value={null} onChange={() => {}} secrets={secrets} testPrefix="m" />);

    const options = Array.from((screen.getByTestId("m-github-auth") as HTMLSelectElement).options).map((o) => o.value);
    expect(options).toEqual(["", "github_token", "BOT_KEY", "APP_PRIVATE_KEY"]);
  });

  it("ProjectForm_MachineTab_OfASavedProject_ReadsItsStoredNames", async () => {
    fetchMock.mockResolvedValue(answer(JSON.stringify({
      secrets: [{ name: "APP_PRIVATE_KEY", setBy: "ann", setAt: "2026-11-30T10:00:00Z", readable: true }], references: [],
    }), 200));
    render(<ProjectForm project={{ id: "alpha", agent: "", tracker: "", repos: [], pipeline: "", pipelines: [], resolution: null }}
      onChange={() => {}} catalog={catalog} capabilities={null} findings={[]} idField={null} isNew={false} />);

    fireEvent.click(screen.getByTestId("form-tab-machine"));

    await waitFor(() => expect(Array.from((screen.getByTestId("form-field-machine-github-auth") as HTMLSelectElement).options)
      .map((o) => o.value)).toEqual(["", "github_token", "APP_PRIVATE_KEY"]));
    expect(String(fetchMock.mock.calls[0][0])).toContain("/api/projects/alpha/secrets");
  });

  it("ProjectSecretsClient_ATextRefusal_IsTheErrorsReason", async () => {
    fetchMock.mockResolvedValue(answer("'db' is no project secret name", 400));

    await expect(putProjectSecrets("alpha", { set: [{ name: "db", value: "v-123456" }] })).rejects.toMatchObject({
      status: 400, reason: "'db' is no project secret name",
    });
    fetchMock.mockResolvedValue(answer(JSON.stringify({ secrets: [], references: [] }), 200));
    await expect(getProjectSecrets("a b")).resolves.toEqual({ secrets: [], references: [] });
    expect(String(fetchMock.mock.calls[1][0])).toContain("/api/projects/a%20b/secrets");
  });
});

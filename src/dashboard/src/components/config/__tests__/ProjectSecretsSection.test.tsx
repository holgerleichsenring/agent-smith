import { describe, it, expect, vi, beforeEach } from "vitest";
import { render, screen, fireEvent, waitFor } from "@testing-library/react";
import { ProjectSecretsSection } from "../ProjectSecretsSection";
import { projectSecretRows } from "../projectSecretRows";
import { getProjectSecrets, putProjectSecrets, type ProjectSecretsView } from "@/lib/configApi";

// 2026-11-30-9f35c: the secrets tab — each name with its source and whether it overrides the installation's value, a
// password field that is never filled and is cleared after a write, no actions without secrets.write, and the note a
// deleted shadow leaves.

const hoisted = vi.hoisted(() => ({ lacks: [] as string[] }));
vi.mock("@/hooks/useLacksPermission", () => ({ useLacksPermission: (p: string) => hoisted.lacks.includes(p) }));
vi.mock("@/lib/configApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/configApi")>()),
  getProjectSecrets: vi.fn(),
  putProjectSecrets: vi.fn(),
}));

const mockedGet = vi.mocked(getProjectSecrets);
const mockedPut = vi.mocked(putProjectSecrets);

const view: ProjectSecretsView = {
  secrets: [
    { name: "DB_URL", setBy: "ann", setAt: "2026-11-30T10:00:00Z", readable: true },
    { name: "OLD_KEY", setBy: "ann", setAt: "2026-11-29T10:00:00Z", readable: true },
    { name: "LOST_KEY", setBy: "ann", setAt: "2026-11-28T10:00:00Z", readable: false },
  ],
  references: [
    { field: "sandbox.secrets.env.DB_URL", name: "DB_URL", source: "project", shadows: true },
    { field: "registries[0].token", name: "FEED_TOKEN", source: "installation", shadows: false },
    { field: "machine.github.auth", name: "BOT_KEY", source: "missing", shadows: false },
    { field: "sandbox.secrets.repo_env.api.DB_URL", name: "DB_URL", source: "project", shadows: true },
  ],
};

beforeEach(() => {
  hoisted.lacks = [];
  mockedGet.mockReset();
  mockedGet.mockResolvedValue(view);
  mockedPut.mockReset();
  mockedPut.mockResolvedValue({ runId: "2026-11-30T10-00-00-abcd", line: "The secrets of project 'alpha' were written." });
});

describe("ProjectSecretsSection", () => {
  it("ProjectSecretsSection_RowShowsSourceAndShadowing", async () => {
    render(<ProjectSecretsSection project="alpha" isNew={false} />);

    await screen.findByTestId("project-secrets");
    expect(screen.getByTestId("project-secret-DB_URL-source")).toHaveTextContent("project");
    expect(screen.getByTestId("project-secret-DB_URL-overrides")).toHaveTextContent("overrides the installation value");
    expect(screen.getByTestId("project-secret-DB_URL")).toHaveTextContent("sandbox.secrets.env.DB_URL, sandbox.secrets.repo_env.api.DB_URL");
    expect(screen.getByTestId("project-secret-FEED_TOKEN-source")).toHaveTextContent("installation");
    expect(screen.getByTestId("project-secret-FEED_TOKEN-installation")).toHaveAttribute("href", "/config/secrets");
    expect(screen.getByTestId("project-secret-BOT_KEY-source")).toHaveTextContent("missing");
    expect(screen.getByTestId("project-secret-OLD_KEY-unused")).toBeInTheDocument();
    expect(screen.getByTestId("project-secret-LOST_KEY-source")).toHaveTextContent("unreadable");
    expect(screen.getByTestId("project-secret-DB_URL-edit")).toHaveTextContent("Replace");
    expect(screen.getByTestId("project-secret-DB_URL-delete")).toBeInTheDocument();
    expect(screen.getByTestId("project-secret-BOT_KEY-edit")).toHaveTextContent("Set");
    expect(screen.queryByTestId("project-secret-BOT_KEY-delete")).toBeNull();
  });

  it("ProjectSecretRows_ANameSeveralFieldsReference_TakesTheBestSourceAndStoredNamesFollow", () => {
    const rows = projectSecretRows({
      secrets: view.secrets,
      references: [
        { field: "sandbox.secrets.env.FEED", name: "FEED", source: "missing", shadows: false },
        { field: "registries[0].token", name: "feed", source: "installation", shadows: false },
      ],
    });

    expect(rows.map((row) => [row.name, row.source, row.unused])).toEqual([
      ["FEED", "installation", false], ["DB_URL", "project", true], ["OLD_KEY", "project", true], ["LOST_KEY", "unreadable", true],
    ]);
    expect(rows[0].fields).toEqual(["sandbox.secrets.env.FEED", "registries[0].token"]);
  });

  it("ProjectSecretsSection_Cancel_ClearsTheValue_AndAnAddClearsTheName", async () => {
    render(<ProjectSecretsSection project="alpha" isNew={false} />);
    await screen.findByTestId("project-secrets");

    fireEvent.click(screen.getByTestId("project-secret-DB_URL-edit"));
    fireEvent.change(screen.getByTestId("project-secret-DB_URL-value"), { target: { value: "typed-then-dropped" } });
    fireEvent.click(screen.getByTestId("project-secret-DB_URL-cancel"));
    fireEvent.click(screen.getByTestId("project-secret-DB_URL-edit"));
    expect((screen.getByTestId("project-secret-DB_URL-value") as HTMLInputElement).value).toBe("");

    fireEvent.change(screen.getByTestId("project-secret-add-name"), { target: { value: "new_key" } });
    fireEvent.change(screen.getByTestId("project-secret-add-value"), { target: { value: "new-key-value-1" } });
    fireEvent.click(screen.getByTestId("project-secret-add-store"));

    await waitFor(() => expect(mockedPut).toHaveBeenCalledWith("alpha", { set: [{ name: "NEW_KEY", value: "new-key-value-1" }] }));
    await waitFor(() => expect((screen.getByTestId("project-secret-add-name") as HTMLInputElement).value).toBe(""));
  });

  it("ProjectSecretsSection_AWriteWhoseReReadFails_KeepsTheRunLine", async () => {
    render(<ProjectSecretsSection project="alpha" isNew={false} />);
    await screen.findByTestId("project-secrets");
    mockedGet.mockRejectedValueOnce(new Error("network down"));

    fireEvent.click(screen.getByTestId("project-secret-OLD_KEY-delete"));

    expect(await screen.findByTestId("project-secrets-failed")).toHaveTextContent("network down");
    expect(screen.getByTestId("project-secrets-run")).toBeInTheDocument();
  });

  it("ProjectSecretsSection_PasswordField_IsNeverFilledAndClearsAfterSave", async () => {
    render(<ProjectSecretsSection project="alpha" isNew={false} />);
    await screen.findByTestId("project-secrets");

    fireEvent.click(screen.getByTestId("project-secret-BOT_KEY-edit"));
    const input = screen.getByTestId("project-secret-BOT_KEY-value") as HTMLInputElement;
    expect(input.type).toBe("password");
    expect(input.value).toBe("");
    fireEvent.change(input, { target: { value: "bot-key-value-123" } });
    fireEvent.click(screen.getByTestId("project-secret-BOT_KEY-store"));

    await waitFor(() => expect(mockedPut).toHaveBeenCalledWith("alpha", { set: [{ name: "BOT_KEY", value: "bot-key-value-123" }] }));
    expect(await screen.findByTestId("project-secrets-run")).toHaveAttribute("href", "/jobs/2026-11-30T10-00-00-abcd");
    expect(screen.queryByTestId("project-secret-BOT_KEY-value")).toBeNull();
    expect(document.body.textContent).not.toContain("bot-key-value-123");
  });

  it("ProjectSecretsSection_LackingSecretsWrite_HidesActions", async () => {
    hoisted.lacks = ["secrets.write"];
    render(<ProjectSecretsSection project="alpha" isNew={false} />);
    await screen.findByTestId("project-secrets");

    expect(screen.queryByTestId("project-secret-DB_URL-edit")).toBeNull();
    expect(screen.queryByTestId("project-secret-DB_URL-delete")).toBeNull();
    expect(screen.queryByTestId("project-secret-add")).toBeNull();
  });

  it("ProjectSecretsSection_LackingSecretsRead_ListsNothing", () => {
    hoisted.lacks = ["secrets.read", "secrets.write"];
    render(<ProjectSecretsSection project="alpha" isNew={false} />);

    expect(screen.getByTestId("project-secrets-no-read")).toHaveTextContent("secrets.read in alpha");
    expect(mockedGet).not.toHaveBeenCalled();
  });

  it("ProjectSecretsSection_NewProject_SaysSaveFirst", () => {
    render(<ProjectSecretsSection project="alpha" isNew />);

    expect(screen.getByTestId("project-secrets-save-first")).toBeInTheDocument();
    expect(mockedGet).not.toHaveBeenCalled();
  });

  it("ProjectSecretsSection_Delete_OfAShadow_SaysTheInstallationValueApplies", async () => {
    render(<ProjectSecretsSection project="alpha" isNew={false} />);
    await screen.findByTestId("project-secrets");

    fireEvent.click(screen.getByTestId("project-secret-DB_URL-delete"));

    await waitFor(() => expect(mockedPut).toHaveBeenCalledWith("alpha", { delete: ["DB_URL"] }));
    expect(await screen.findByTestId("project-secrets-note")).toHaveTextContent("The installation's value of DB_URL applies again.");
  });

  it("ProjectSecretsSection_ARefusal_ShowsTheRoutesText", async () => {
    const { ApiResponseError } = await import("@/lib/apiResponse");
    mockedPut.mockRejectedValueOnce(new ApiResponseError("/api/projects/alpha/secrets", 400, "HTTP 400", "'db' is no project secret name"));
    render(<ProjectSecretsSection project="alpha" isNew={false} />);
    await screen.findByTestId("project-secrets");

    fireEvent.change(screen.getByTestId("project-secret-add-name"), { target: { value: "db" } });
    fireEvent.change(screen.getByTestId("project-secret-add-value"), { target: { value: "some-value-1" } });
    fireEvent.click(screen.getByTestId("project-secret-add-store"));

    expect(await screen.findByTestId("project-secrets-refusal")).toHaveTextContent("'db' is no project secret name");
    expect((screen.getByTestId("project-secret-add-value") as HTMLInputElement).value).toBe("");
  });
});

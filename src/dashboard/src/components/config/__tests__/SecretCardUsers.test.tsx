import { render, screen } from "@testing-library/react";
import { describe, it, expect } from "vitest";
import { EntityCard, secretUsers } from "../EntityCard";
import type { ConfigCatalog } from "../useConfigCatalog";
import { translator } from "@/lib/i18n/translate";

// 2026-11-18-dafc: a secret named by a registry token is in use.
const CATALOG = {
  agents: [],
  trackers: [{ id: "jira", type: "jira", authSecret: "JIRA_TOKEN" }],
  connections: [],
  repos: [],
  projects: [],
  "mcp-servers": [],
  "design-sources": [],
  secrets: [],
} as unknown as ConfigCatalog;

const REGISTRIES = [
  { host: "npm.example.com", username: "", token: "${FEED_TOKEN}" },
  { host: "nuget.example.com", username: "ci", token: " PLAIN_TOKEN " },
];

describe("secretUsers", () => {
  it("names a registry whose token is ${id} or the bare id", () => {
    expect(secretUsers(translator("en"), CATALOG, REGISTRIES, "FEED_TOKEN")).toEqual(["registry npm.example.com"]);
    expect(secretUsers(translator("en"), CATALOG, REGISTRIES, "PLAIN_TOKEN")).toEqual(["registry nuget.example.com"]);
  });

  it("does not match a secret whose id is only part of a token", () => {
    expect(secretUsers(translator("en"), CATALOG, REGISTRIES, "FEED")).toEqual([]);
  });

  // 2026-12-01-3515a: a PoC target's Argo CD token is a use, read from the fetched pocs setting (no pull token any more).
  it("names a PoC target whose argo token_secret is the secret", () => {
    const targets = [
      { name: "main", registry: { loginServer: "r.example.internal", repository: "pocs" }, argo: { tokenSecret: "POC_ARGO" } },
      { name: "legacy", registry: null, argo: null },
    ] as unknown as Parameters<typeof secretUsers>[4];
    expect(secretUsers(translator("en"), CATALOG, REGISTRIES, "poc_argo", targets)).toEqual(["PoC target main"]);
    expect(secretUsers(translator("en"), CATALOG, REGISTRIES, "OTHER", targets)).toEqual([]);
  });

  // 2026-11-30-a950: a catalog repository's auth and every machine identity (a project's, the PoCs') are users too.
  it("names a repository, a project's machine identity and the PoCs' machine identity", () => {
    const catalog = {
      ...CATALOG,
      repos: [{ id: "legacy-repo", name: "https://example.com/r", branch: "main", authSecret: "REPO_TOKEN" }],
      projects: [{ id: "app", machine: { name: "bot", email: "bot@example.com", gitlab: { auth: "BOT_KEY" } } }],
    } as unknown as ConfigCatalog;
    const pocMachine = { name: "poc-bot", email: "poc@example.com", azureDevops: { auth: "POC_SP" } };

    expect(secretUsers(translator("en"), catalog, [], "repo_token")).toEqual(["legacy-repo"]);
    expect(secretUsers(translator("en"), catalog, [], "BOT_KEY")).toEqual(["app's machine identity"]);
    expect(secretUsers(translator("en"), catalog, [], "POC_SP", [], pocMachine)).toEqual(["the PoCs' machine identity"]);
    expect(secretUsers(translator("en"), catalog, [], "UNUSED", [], pocMachine)).toEqual([]);
  });

  it("keeps the catalog users", () => {
    expect(secretUsers(translator("en"), CATALOG, REGISTRIES, "JIRA_TOKEN")).toEqual(["jira"]);
  });
});

describe("secret card", () => {
  it("reads 'used by registry <host>' for a registry token", () => {
    render(
      <EntityCard kind="secrets" entity={{ id: "FEED_TOKEN" }} catalog={CATALOG} onEdit={() => {}} registries={REGISTRIES} />,
    );
    expect(screen.getByTestId("config-secret-redaction-FEED_TOKEN")).toHaveTextContent("used by registry npm.example.com");
  });

  it("reads 'used by PoC target <name>' for an Argo CD token", () => {
    const targets = [{ name: "main", argo: { tokenSecret: "POC_ARGO" } }] as unknown as Parameters<typeof secretUsers>[4];
    render(<EntityCard kind="secrets" entity={{ id: "POC_ARGO" }} catalog={CATALOG} onEdit={() => {}} pocTargets={targets} />);
    expect(screen.getByTestId("config-secret-redaction-POC_ARGO")).toHaveTextContent("used by PoC target main");
  });

  // 2026-11-23-78d7: the card says where the value comes from.
  const stored = { name: "deploy_token", setBy: "ada", setAt: "2026-11-17T10:00:00Z", keyId: "env:1", keyCurrent: true, readable: true };
  const source = (state: Parameters<typeof EntityCard>[0]["secretState"]) => {
    render(<EntityCard kind="secrets" entity={{ id: "DEPLOY_TOKEN" }} catalog={CATALOG} onEdit={() => {}} secretState={state} />);
    return screen.queryByTestId("config-secret-source-DEPLOY_TOKEN")?.textContent ?? null;
  };

  it("names who stored the value and when", () => {
    expect(source({ name: "DEPLOY_TOKEN", variable: "DEPLOY_TOKEN", fromEnvironment: false, stored })).toBe(
      ` · stored, set by ada on ${new Date(stored.setAt).toLocaleDateString("en-GB")}`,
    );
  });

  it("names the environment variable when the value comes from there", () => {
    expect(source({ name: "DEPLOY_TOKEN", variable: "CI_DEPLOY_TOKEN", fromEnvironment: true, stored: null })).toBe(
      " · from the environment ($CI_DEPLOY_TOKEN)",
    );
  });

  it("says the environment wins over a stored value", () => {
    expect(source({ name: "DEPLOY_TOKEN", variable: "DEPLOY_TOKEN", fromEnvironment: true, stored })).toBe(
      " · from the environment ($DEPLOY_TOKEN), which wins over the stored value",
    );
  });

  it("says a stored value the current key cannot open", () => {
    expect(source({ name: "DEPLOY_TOKEN", variable: "DEPLOY_TOKEN", fromEnvironment: false, stored: { ...stored, readable: false } }))
      .toBe(" · stored, but the current master key cannot open it");
  });

  it("says no value yet when neither is set", () => {
    expect(source({ name: "DEPLOY_TOKEN", variable: "DEPLOY_TOKEN", fromEnvironment: false, stored: null })).toBe(" · no value yet");
  });

  it("claims no source while the state is unknown", () => {
    expect(source(null)).toBeNull();
  });

  it("still reads 'not referenced yet' when nothing names it", () => {
    render(<EntityCard kind="secrets" entity={{ id: "UNUSED" }} catalog={CATALOG} onEdit={() => {}} />);
    expect(screen.getByTestId("config-secret-redaction-UNUSED")).toHaveTextContent("not referenced yet");
  });
});

import { describe, it, expect, vi, beforeEach } from "vitest";
import { render, screen } from "@testing-library/react";
import type { ImageTrustBoundary, InheritedSandboxProjection, SandboxSetting } from "@/lib/configApi";
import { SettingsForm } from "../SettingsForm";

// 2026-12-02-cd21: a cleared Agent registry is the built-in one. The field shows the registry
// the server says is in force as its placeholder, and still renders when that is unknown.

const BOUNDARY: ImageTrustBoundary = {
  registries: [],
  registriesAreDefault: true,
  defaultRegistries: ["ghcr.io/"],
  description: "ghcr.io/",
};

vi.mock("@/lib/configApi", () => ({
  fetchImageTrust: () => Promise.resolve(BOUNDARY),
}));

let inherited: InheritedSandboxProjection | null = null;

vi.mock("../ConfigCatalogProvider", () => ({
  useConfigCatalogContext: () => ({ catalog: null }),
  useInheritedSandbox: () => inherited,
}));

const CLEARED: SandboxSetting = {
  agentRegistry: "",
  agentVersion: "",
  stepTimeoutSeconds: 900,
  runCommandTimeoutSeconds: 300,
  maxConcurrentSandboxes: null,
  holdSeconds: null,
};

function projection(registry: string): InheritedSandboxProjection {
  return {
    processWide: { agentRegistry: { value: registry, source: "code-default" } },
    projects: {},
  } as unknown as InheritedSandboxProjection;
}

function renderForm() {
  render(
    <SettingsForm settingKey="sandbox" value={CLEARED} onChange={vi.fn()} capabilities={null} persisted={CLEARED} />,
  );
  return screen.getByTestId("setting-sandbox-registry").querySelector("input") ??
    screen.getByTestId("setting-sandbox-registry");
}

beforeEach(() => {
  inherited = null;
});

describe("Sandbox settings — Agent registry", () => {
  it("ClearedRegistry_ShowsTheRegistryInForceAsPlaceholder", () => {
    inherited = projection("ghcr.io/codeably-ai");

    const field = renderForm();

    expect(field).toHaveValue("");
    expect(field).toHaveAttribute("placeholder", "ghcr.io/codeably-ai");
  });

  it("ProjectionUnavailable_RendersWithoutAPlaceholder", () => {
    const field = renderForm();

    expect(field).toHaveValue("");
    expect(field).not.toHaveAttribute("placeholder");
  });
});

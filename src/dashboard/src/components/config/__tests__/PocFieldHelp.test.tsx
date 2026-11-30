import { useState } from "react";
import { fireEvent, render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { PocsSetting, PocTargetSetting, StudioEntity } from "@/lib/configApi";
import {
  POC_ARCHIVE_DEFAULTS, POC_GITOPS_DEFAULTS, POC_LIFETIME_DEFAULTS, POC_ROLLOUT_DEFAULTS, POC_SCAN_DEFAULTS, POC_VARIABLES_DEFAULTS, PocsSettingsForm,
  newPocTarget, type PocsCatalog,
} from "../PocsSettingsForm";
import { PocBuildFields } from "../PocBuildFields";
import { InfoTip } from "../InfoTip";
import { pocSourceHost } from "../pocSourceHost";

// 2026-11-30-4b84c: the build section shows the source host's names only, and every PoC target field carries an (i).

const connection = (id: string, type: string) => ({ id, type, authSecret: "TOKEN" }) as StudioEntity;
const CONNECTIONS = [connection("azdo", "azure_devops"), connection("gh", "github"), connection("lab", "gitlab"), connection("odd", "svn")];
const REPOS = [{ id: "poc-source", name: "poc-source", branch: "main" } as StudioEntity];
const BUILD_NAMES = ["pipeline", "githubEnvironment", "gitlabEnvironment", "pushUserSecret", "pushPasswordSecret", "azureServiceConnection"];

describe("pocSourceHost", () => {
  it("pocSourceHost_ConnectionValue_TakesTheConnectionsType", () => {
    expect(pocSourceHost("azdo/poc-source", CONNECTIONS, REPOS)).toBe("azuredevops");
    expect(pocSourceHost("gh/poc-source", CONNECTIONS, REPOS)).toBe("github");
    expect(pocSourceHost("lab/poc-source", CONNECTIONS, REPOS)).toBe("gitlab");
  });

  it("pocSourceHost_CatalogRepoUnknownConnectionOrType_IsNull", () => {
    expect(pocSourceHost("poc-source", CONNECTIONS, REPOS)).toBeNull();
    expect(pocSourceHost("nowhere/poc-source", CONNECTIONS, REPOS)).toBeNull();
    expect(pocSourceHost("odd/poc-source", CONNECTIONS, REPOS)).toBeNull();
    expect(pocSourceHost("", CONNECTIONS, REPOS)).toBeNull();
  });
});

describe("PocBuildFields", () => {
  const target = (sourceRepo: string): PocTargetSetting => ({ ...newPocTarget(), name: "main", sourceRepo });
  const shown = () => BUILD_NAMES.filter((key) => screen.queryByTestId(`b-${key}`) !== null);

  it("PocBuildFields_AzureDevOpsSource_ShowsPipelineAndServiceConnectionOnly", () => {
    render(<PocBuildFields target={target("azdo/poc-source")} host="azuredevops" enabled testId="b" onChange={() => {}} />);
    fireEvent.click(screen.getByTestId("b-toggle"));

    expect(shown()).toEqual(["pipeline", "azureServiceConnection"]);
    expect(screen.getByTestId("b-intro")).toHaveTextContent("azure-pipelines.poc-build.yml");
    expect(screen.queryByTestId("b-unknown-host")).toBeNull();
  });

  it("PocBuildFields_GitHubAndGitLab_ShowTheirEnvironmentAndThePushNames", () => {
    const { unmount } = render(<PocBuildFields target={target("gh/x")} host="github" enabled testId="b" onChange={() => {}} />);
    fireEvent.click(screen.getByTestId("b-toggle"));
    expect(shown()).toEqual(["githubEnvironment", "pushUserSecret", "pushPasswordSecret"]);
    unmount();
    render(<PocBuildFields target={target("lab/x")} host="gitlab" enabled testId="b" onChange={() => {}} />);
    fireEvent.click(screen.getByTestId("b-toggle"));
    expect(shown()).toEqual(["gitlabEnvironment", "pushUserSecret", "pushPasswordSecret"]);
  });

  it("PocBuildFields_UnknownHost_ShowsAllSixUnderTheUnknownLine", () => {
    render(<PocBuildFields target={target("poc-source")} host={null} enabled testId="b" onChange={() => {}} />);
    fireEvent.click(screen.getByTestId("b-toggle"));

    expect(shown()).toEqual(BUILD_NAMES);
    expect(screen.getByTestId("b-unknown-host")).toBeInTheDocument();
  });
});

describe("InfoTip", () => {
  it("InfoTip_OpensOnClickAndFocus_ClosesOnEscape_AndDescribesTheButton", () => {
    render(<InfoTip label="Login server" text="The registry's host name." />);
    const button = screen.getByRole("button", { name: "About Login server" });
    const tip = screen.getByRole("tooltip", { hidden: true });

    expect(button).toHaveAccessibleDescription("The registry's host name.");
    expect(tip).not.toBeVisible();
    fireEvent.click(button);
    expect(tip).toBeVisible();
    fireEvent.keyDown(button, { key: "Escape" });
    expect(tip).not.toBeVisible();
    fireEvent.focus(button);
    expect(tip).toBeVisible();
    fireEvent.blur(button);
    expect(tip).not.toBeVisible();
  });
});

describe("PocsSettingsForm field help", () => {
  const value: PocsSetting = {
    enabled: false, projectAgent: null, projectTracker: null, targets: [{ ...newPocTarget(), name: "main" }],
    archive: POC_ARCHIVE_DEFAULTS, scan: POC_SCAN_DEFAULTS, blockedRetentionDays: 7, variables: POC_VARIABLES_DEFAULTS,
    gitops: POC_GITOPS_DEFAULTS, rollout: POC_ROLLOUT_DEFAULTS, runWallTimeSeconds: 2700, readinessPathMaxChars: 256,
    lifetime: POC_LIFETIME_DEFAULTS,
  };
  const catalog: PocsCatalog = { agents: [], trackers: [], repos: REPOS, connections: CONNECTIONS, secrets: [] };

  function Harness() {
    const [current, setCurrent] = useState<PocsSetting>(value);
    return <PocsSettingsForm value={current} catalog={catalog} onChange={(next) => setCurrent(next as PocsSetting)} />;
  }

  it("PocsSettingsForm_EveryPocTargetField_CarriesAnInfoTip", () => {
    render(<Harness />);
    const id = "setting-pocs-target-0";
    for (const section of ["registry", "build", "secrets", "ingress", "auth", "network", "quota", "container", "argo"]) {
      const toggle = screen.getByTestId(`${id}-${section}-toggle`);
      if (toggle.closest("[data-open]")?.getAttribute("data-open") !== "true") fireEvent.click(toggle);
    }
    const target = screen.getByTestId(id);
    const fields = [...target.querySelectorAll<HTMLElement>(".field")]
      .filter((field) => !field.parentElement?.closest(".field") && !field.dataset.testid?.endsWith("-check"))
      .filter((field) => field.querySelector(":scope > label"));

    expect(fields.length).toBeGreaterThan(50);
    for (const field of fields) {
      const label = field.querySelector(":scope > label")!;
      expect(within(label as HTMLElement).queryByTestId("infotip"), label.textContent ?? "").not.toBeNull();
    }
  });
});

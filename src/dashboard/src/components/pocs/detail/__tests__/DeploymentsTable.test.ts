import { describe, expect, it } from "vitest";
import { translator } from "@/lib/i18n/translate";
import type { PocDetail, PocRevisionRow } from "@/lib/pocsApi";
import { byWords, deploymentAction } from "../DeploymentsTable";

// 2026-12-02-29a3b: a Deployments row's one action and its "by" words.

const t = translator("en");

function poc(over: Partial<PocDetail> = {}): PocDetail {
  return {
    id: 4, name: "todo", title: "todo", address: "todo", project: "poc-ann", target: "main", host: null, url: null, state: "ready",
    ownerName: "Ann", lastRunId: null, desired: { replicas: 1, revision: 3, imageDigest: null, readinessPath: null },
    deletePending: false, mayAct: true, acts: { stop: true, start: false, rollback: true, apply: true, delete: true, remove: true },
    readinessPathMaxChars: 200, audit: [], ...over,
  };
}

function row(over: Partial<PocRevisionRow> = {}): PocRevisionRow {
  return {
    number: 2, state: "built", digest: null, rolloutState: "healthy", rolloutAt: null, runId: "r-2", commitSha: null,
    mayRollBack: false, current: false, ...over,
  };
}

describe("deploymentAction", () => {
  it("deploymentAction_RetryFirst_ThenRollBack_ThenFindings_ThenWhy", () => {
    expect(deploymentAction(poc({ retryRevision: 2 }), row({ mayRollBack: true }), true)).toEqual({ kind: "retry" });
    expect(deploymentAction(poc(), row({ mayRollBack: true }), false)).toEqual({ kind: "rollback" });
    expect(deploymentAction(poc({ acts: { ...poc().acts, rollback: false } }), row({ mayRollBack: true }), false)).toBeNull();
    expect(deploymentAction(poc(), row({ state: "blocked" }), true)).toEqual({ kind: "findings", href: "/pocs/4/revisions/2" });
    expect(deploymentAction(poc(), row(), true)).toEqual({ kind: "why", href: "/pocs/4/rollouts/r-2" });
    expect(deploymentAction(poc(), row({ runId: null }), true)).toEqual({ kind: "why", href: "/pocs/4/revisions/2" });
    expect(deploymentAction(poc(), row(), false)).toBeNull();
  });
});

describe("byWords", () => {
  it("byWords_NameWithFilesOrFirstImport_OrWhatIsKnown", () => {
    expect(byWords(t, row({ by: "Ann", changedFiles: 14 }))).toBe("Ann · 14 files");
    expect(byWords(t, row({ by: "Ann", changedFiles: 1 }))).toBe("Ann · 1 file");
    expect(byWords(t, row({ by: "Ann", firstImport: true }))).toBe("Ann · first import");
    expect(byWords(t, row({ by: "Ann" }))).toBe("Ann");
    expect(byWords(t, row())).toBe("");
  });
});

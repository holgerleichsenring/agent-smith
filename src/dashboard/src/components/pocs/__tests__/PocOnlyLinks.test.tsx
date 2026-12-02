import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PocDetail, PocRevisionView, PocRolloutView, PocRow } from "@/lib/pocsApi";
import type { ShellScope } from "@/lib/shellScope";

// 2026-12-01-7cfbb: a PoC-only caller's PoC pages lead to no generic run page, pipeline or git commit; a caller the
// whole shell is for keeps every one of them.

const shell = vi.hoisted(() => ({ scope: "pocs" as ShellScope }));
vi.mock("@/hooks/useShellScope", () => ({ useShellScope: () => shell.scope }));
vi.mock("@/hooks/useRunStepEvents", () => ({ useRunStepEvents: () => ({ events: [] }) }));

import { PocCard } from "../PocCard";
import { OverviewSection } from "../detail/OverviewSection";
import type { ActProgress } from "../detail/useActProgress";
import { PocRevisionDetail } from "../blocked/PocRevisionPage";
import { PocRolloutDetail } from "../rollout/PocRolloutPage";

const ROW: PocRow = {
  id: 4, name: "todo", title: "todo", address: "todo", project: "poc-ann", target: "lab", host: "todo.poc.example.internal", state: "ready",
  ownerName: "Ann", lastRunId: "r-7", latestRevision: 2,
};

const DETAIL = {
  ...ROW, url: "https://todo.poc.example.internal",
  desired: { replicas: 1, revision: 2, imageDigest: null, readinessPath: null }, deletePending: false, mayAct: true,
  acts: { stop: true, start: false, rollback: false, apply: true, delete: true }, readinessPathMaxChars: 256, audit: [],
} as unknown as PocDetail;

const REVISION = {
  pocId: 4, name: "todo", revision: 2, latestRevision: 2, state: "built", runId: "r-7", commitSha: "1111111aaaaaaa",
  verdict: { blocks: [], notes: [], isBlocked: false, overrulable: false }, explanation: null, mayOverrule: false, whyNot: null,
  digest: "sha256:" + "c".repeat(64), pipelineUrl: "https://git.example.internal/actions/runs/91",
} as PocRevisionView;

const ROLLOUT: PocRolloutView = {
  pocId: 4, name: "todo", runId: "r-7", revision: 2, state: "ready", rolloutState: "healthy", rolloutAt: "2026-11-23T10:05:00Z",
  url: "https://todo.poc.example.internal", pipelineUrl: "https://git.example.internal/actions/runs/91",
  sourceCommitSha: "1111111aaaaaaa", gitopsCommitSha: "2222222bbbbbbb", gitopsCommitUrl: "https://git.example.internal/commit/2222222",
};

const STEPS = ["PocIntakeCommand", "PocPipelineBuildCommand", "GitOpsCommitCommand"].map((commandName, stepIndex) => ({
  stepIndex, stepName: commandName, displayName: null, commandName, planned: false, status: "success", durationSeconds: 1,
  resultMessage: null, llmCalls: 0, costUsd: 0, sandboxCommands: 0, subAgents: 0,
}));

const IDLE: ActProgress = {
  card: null, busyAct: null, otherRun: false, following: false, begin: () => undefined, queued: () => undefined, drop: () => undefined,
  revision: null,
};

function pages() {
  return render(
    <>
      <PocCard poc={ROW} />
      {/* 2026-12-02-765fd: the last-run link moved from the header to the Running tab's last act (2026-12-02-29a3a: Overview). */}
      <OverviewSection poc={DETAIL} revisions={[]} busy={false} onAct={async () => true} progress={IDLE} />
      <PocRevisionDetail view={REVISION} />
      <PocRolloutDetail view={ROLLOUT} steps={STEPS} revision={REVISION} />
    </>,
  );
}

const INTERNAL = /\/jobs\/|\/runs\/|git\.example\.internal/;

describe("PoC pages and internal links", () => {
  beforeEach(() => {
    shell.scope = "pocs";
  });

  it("PocPages_PocsScope_LinkNoRunPipelineOrCommit", () => {
    const view = pages();
    const hrefs = Array.from(view.container.querySelectorAll("a")).map((a) => a.getAttribute("href") ?? "");
    expect(hrefs.filter((href) => INTERNAL.test(href))).toEqual([]);
    expect(screen.getByTestId("poc-rollout-chain-gitops-commit")).toHaveTextContent("2222222");
  });

  it("PocPages_FullScope_KeepTheirLinks", () => {
    shell.scope = "full";
    pages();
    expect(screen.getByTestId("poc-card-4-run")).toBeInTheDocument();
    expect(screen.getByTestId("poc-detail-last-run")).toBeInTheDocument();
    expect(screen.getByTestId("poc-revision-run")).toBeInTheDocument();
    expect(screen.getByTestId("poc-revision-pipeline")).toBeInTheDocument();
    expect(screen.getByTestId("poc-rollout-run")).toBeInTheDocument();
    expect(screen.getByTestId("poc-rollout-chain-gitops-commit")).toHaveAttribute("href", ROLLOUT.gitopsCommitUrl);
    expect(screen.getByTestId("poc-rollout-chain-build-pipeline")).toHaveAttribute("href", ROLLOUT.pipelineUrl);
  });
});

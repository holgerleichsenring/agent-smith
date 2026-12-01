"use client";

import { useState } from "react";
import type { PocTargetSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { installPocTarget, type PocTargetInstalled } from "@/lib/pocsApi";
import { DraftCheckPanel } from "./DraftCheckPanel";
import { DrawerSection, TextField } from "./formFields";
import { PocsFieldNotes } from "./PocsFieldNotes";
import type { PocSourceHost } from "./pocSourceHost";

// 2026-11-23-933dd: how a PoC target's image is built — by a pipeline of its source repo's host, which Install writes
// into that repo. Install starts a run on the saved configuration; it needs pocs.admin and the PoCs switch on.
// 2026-12-01-ebf3b: the build has no settings of its own any more (its names and timings are fixed): the section shows
// the source host's one-time steps, Install and a read-only status check of the saved target.
// 2026-12-01-86a1: one setting again, the agent pool every job runs on (empty: Microsoft-hosted ubuntu-latest).

export function PocBuildFields({ target, host, enabled, testId, problems, onChange }: {
  target: PocTargetSetting; host: PocSourceHost | null; enabled: boolean; testId: string;
  problems?: string[]; onChange: (patch: Partial<PocTargetSetting>) => void;
}) {
  const t = useT();
  return (
    <DrawerSection title={t("config.pocs.build.title")} testId={testId}>
      <span className="help">{t("config.pocs.build.help")}</span>
      {host
        ? <span className="help" data-testid={`${testId}-intro`}>{t(`config.pocs.build.intro.${host}`)}</span>
        : <span className="help" data-testid={`${testId}-unknown-host`}>{t("config.pocs.build.unknownHost")}</span>}
      {host === "azuredevops" && (
        <>
          <span className="help" data-testid={`${testId}-nothing`}>{t("config.pocs.build.azureNothing")}</span>
          <span className="help">{t("config.pocs.build.azureIdentity")}</span>
        </>
      )}
      <TextField label={t("config.pocs.build.agentPool")} info={t("config.pocs.build.agentPool.info")} value={target.agentPool ?? ""} mono
        placeholder="ubuntu-latest" testId={`${testId}-agent-pool`} help={t("config.pocs.build.agentPool.help")}
        onChange={(v) => onChange({ agentPool: v || null })} />
      <PocsFieldNotes testId={`${testId}-agent-pool`} problems={problems} />
      <PocInstall target={target.name} enabled={enabled} testId={`${testId}-install`} />
      {target.name && (
        <DraftCheckPanel kind="poc-build" target={target.name} label={t("config.pocs.build.check")}
          help={t("config.pocs.build.check.help")} testId={`${testId}-check`} />
      )}
      <span className="help">{t("config.pocs.build.wallTime")}</span>
    </DrawerSection>
  );
}

type Install = { status: "idle" } | { status: "running" } | { status: "done"; answer: PocTargetInstalled } | { status: "failed"; message: string };

function PocInstall({ target, enabled, testId }: { target: string; enabled: boolean; testId: string }) {
  const t = useT();
  const [install, setInstall] = useState<Install>({ status: "idle" });
  const run = () => {
    setInstall({ status: "running" });
    installPocTarget(target)
      .then((answer) => setInstall({ status: "done", answer }))
      .catch((err: unknown) => setInstall({ status: "failed", message: err instanceof Error ? err.message : String(err) }));
  };
  return (
    <div className="field">
      <button type="button" className="btn" data-testid={testId} disabled={!enabled || !target || install.status === "running"} onClick={run}>
        {install.status === "running" ? t("config.pocs.build.installing") : t("config.pocs.build.install")}
      </button>
      <span className="help" data-testid={`${testId}-said`}>
        {!enabled ? t("config.pocs.build.installOff")
          : install.status === "done" ? install.answer.message
          : install.status === "failed" ? t("config.pocs.build.installFailed", { message: install.message })
          : t("config.pocs.build.installHelp")}
      </span>
    </div>
  );
}

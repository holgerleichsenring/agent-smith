"use client";

import { useState } from "react";
import type {
  PocArchiveSetting, PocDisplaySetting, PocGitOpsSetting, PocLifetimeSetting, PocRolloutSetting, PocScanSetting, PocsSetting, PocTargetSetting, PocVariablesSetting, SettingValue, StudioEntity,
} from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import { CheckField, DrawerSection, NumberField, RefSelect, SelectField, TextField, keep } from "./formFields";
import { newPocRegistry, PocRegistryFields } from "./PocRegistryFields";
import { PocBuildFields } from "./PocBuildFields";
import { newPocSecrets, PocSecretsFields } from "./PocSecretsFields";
import { PocTemplateCheckPanel } from "./PocTemplateCheckPanel";
import { PocArgoFields } from "./PocArgoFields";
import { SourceRepoPicker } from "./SourceRepoPicker";
import { pocSourceHost } from "./pocSourceHost";
import { PocsFieldNotes } from "./PocsFieldNotes";
import { placePocsProblems } from "./pocsProblems";
import { MachineIdentityFields } from "./MachineIdentityFields";

// 2026-11-23-933da: the PoCs settings (agentsmith.yml pocs:) — the switch first, then the agent and tracker every
// person's poc- project names, then the targets. Every field stays editable while the switch is off, so a target can
// be set up before anyone sees the page. The server refuses what PocsConfig.Problems() names; this form only edits.
// 2026-11-23-c81ee: the lifetime block (pass interval, extension days and allowance, unseen delete) is always sent.
// 2026-11-24-f965: while the switch is on, an empty agent, tracker, target list, target name or source repository says
// "required" at its field; a refused save's sentences are placed at the fields their keys name (pocsProblems).
// 2026-11-25-0873: the machine identity every PoC act runs under (pocs.machine), the same fields as a project's.

export interface PocsCatalog {
  agents: StudioEntity[];
  trackers: StudioEntity[];
  repos: StudioEntity[];
  connections: StudioEntity[];
  /** 2026-11-23-933de: the registry pull token is picked from the secrets catalog. */
  secrets: StudioEntity[];
}

export const DOMAIN_PLACEHOLDER = "{app}.poc.example.internal";

/** 2026-11-23-933db: the server's archive defaults (PocArchiveLimits). A value read without archive is given these, and
 *  every change sends archive back, because a save without it would reset the limits. */
export const POC_ARCHIVE_DEFAULTS: PocArchiveSetting = {
  maxZipMb: 25, maxUnpackedMb: 100, maxEntries: 2000, maxRatio: 100, maxPathChars: 240, maxFileMb: 10, maxBinaryMb: 20,
  maxDockerfileKb: 64, mismatchRatioPercent: 50, mismatchFileLimit: 100,
};

/** 2026-11-23-933dc: the server's scan defaults (PocScanConfig). Like archive, scan and blockedRetentionDays are always
 *  sent back. 2026-11-23-933dg: an empty image means the server's pinned default; an operator sets one only for a mirror. */
export const POC_SCAN_DEFAULTS: PocScanSetting = {
  osvImage: "", timeoutSeconds: 300, unfixedCriticalBlock: true, secretMinConfidence: 8, trivyImage: "",
};

export const POC_BLOCKED_RETENTION_DAYS_DEFAULT = 7;

/** 2026-11-23-933dg: the server's default images, shown as placeholders. */
export const OSV_IMAGE_PLACEHOLDER =
  "ghcr.io/google/osv-scanner:v2.2.4@sha256:f7ba4be68bac8086b1f88fd598fdca1ca67239c79ad2c2b5c78e03a82e5187c4";

export const TRIVY_IMAGE_PLACEHOLDER =
  "aquasec/trivy:0.76.2@sha256:8f6bb947dbc528902e11f2f5be52f7b519f6a39d5d148f41166f2040499768fb";

/** 2026-11-23-933dg: the server's variables bounds (PocVariablesConfig); like archive, always sent back. */
export const POC_VARIABLES_DEFAULTS: PocVariablesSetting = { maxNames: 64, maxValueKb: 4 };

/** 2026-11-23-c81eb: the server's GitOps commit defaults (PocGitOpsConfig); like archive, always sent back. */
export const POC_GITOPS_DEFAULTS: PocGitOpsSetting = { commitAttempts: 3, maxFolderFiles: 500 };

/** 2026-11-23-c81ec: the server's rollout defaults (PocRolloutConfig) and the PoC run wall-time budget; like archive,
 *  always sent back. */
export const POC_ROLLOUT_DEFAULTS: PocRolloutSetting = {
  pollSeconds: 10, deadlineSeconds: 600, endMarginSeconds: 60, commitAllowanceSeconds: 120, addressWaitSeconds: 180,
};

export const POC_RUN_WALL_TIME_SECONDS_DEFAULT = 2700;
/** 2026-11-23-c81ed: the server's default of pocs.readiness_path_max_chars (PocsConfig); always sent like the rest. */
export const POC_READINESS_PATH_MAX_CHARS_DEFAULT = 256;

/** 2026-12-01-b518c: the server's display defaults (PocDisplayConfig); always sent back like the rest. */
export const POC_DISPLAY_DEFAULTS: PocDisplaySetting = { imageMaxKb: 512, titleMaxChars: 80 };

/** 2026-11-23-c81ee: the server's lifetime defaults (PocLifetimeConfig); like archive, always sent back. */
export const POC_LIFETIME_DEFAULTS: PocLifetimeSetting = {
  intervalSeconds: 3600, extendDays: 90, maxOwnerExtensions: 2, unseenDeleteAfterDays: 30,
};

/** A new target carries the server's defaults; the address has none, only a placeholder. 2026-12-01-f674: the deploy
 *  location is proposed empty (the GitOps repo root, one file per PoC); an absent key still reads 'deploy' on the server. */
export function newPocTarget(): PocTargetSetting {
  return {
    name: "", sourceRepo: "", gitopsRepo: null, root: "pocs", deployRoot: "", templatePath: "poc-template",
    domainPattern: null, lifetimeDays: 90, reminderDays: [14, 7, 1], perPersonLimit: 3, registry: newPocRegistry(),
    secrets: newPocSecrets(), gateway: { name: null, namespace: null }, argo: null,
  };
}

export function PocsSettingsForm({ value, onChange, catalog, saveError = null }: {
  value: PocsSetting; onChange: (v: SettingValue) => void; catalog: PocsCatalog;
  /** 2026-11-24-f965: the last refused save's message; its sentences are placed at their fields. */
  saveError?: string | null;
}) {
  const t = useT();
  const archive = value.archive ?? POC_ARCHIVE_DEFAULTS;
  const scan = value.scan ?? POC_SCAN_DEFAULTS;
  const blockedRetentionDays = value.blockedRetentionDays ?? POC_BLOCKED_RETENTION_DAYS_DEFAULT;
  const variables = value.variables ?? POC_VARIABLES_DEFAULTS;
  const gitops = value.gitops ?? POC_GITOPS_DEFAULTS;
  const rollout = value.rollout ?? POC_ROLLOUT_DEFAULTS;
  const runWallTimeSeconds = value.runWallTimeSeconds ?? POC_RUN_WALL_TIME_SECONDS_DEFAULT;
  const readinessPathMaxChars = value.readinessPathMaxChars ?? POC_READINESS_PATH_MAX_CHARS_DEFAULT;
  const lifetime = value.lifetime ?? POC_LIFETIME_DEFAULTS;
  const display = value.display ?? POC_DISPLAY_DEFAULTS;
  // 2026-11-23-933dg: a target read without a secrets block is given the defaults and sends them back;
  // 2026-11-23-c81eb: so is one without an ingress, auth, network, quota or container block. 2026-11-30-c7d6: argo is
  // optional, so a target without it stays without it until its Argo section is edited.
  // 2026-12-01-ebf3c: the ingress, auth, network, quota and container blocks are retired; a loaded target's are not sent back.
  const targets = (value.targets ?? []).map((loaded) => {
    const target: Record<string, unknown> = { ...loaded, secrets: loaded.secrets ?? newPocSecrets(), argo: loaded.argo ?? null };
    for (const retired of RETIRED_TARGET_BLOCKS) delete target[retired];
    return target as unknown as PocTargetSetting;
  });
  const set = (patch: Partial<PocsSetting>) =>
    onChange({
      ...value, archive, scan, blockedRetentionDays, variables, gitops, rollout, runWallTimeSeconds, readinessPathMaxChars,
      lifetime, display, targets, ...patch,
    });
  const setAt = (i: number, patch: Partial<PocTargetSetting>) =>
    set({ targets: targets.map((target, j) => (j === i ? { ...target, ...patch } : target)) });
  const problems = placePocsProblems(saveError, targets.map((target) => target.name));
  const on = value.enabled;
  return (
    <>
      <CheckField label={t("config.pocs.enabled.label")} value={value.enabled} onChange={(v) => set({ enabled: v })}
        testId="setting-pocs-enabled" help={t("config.pocs.enabled.help")} />
      <span className="help">{t("config.pocs.projects.help")}</span>
      <RefSelect label={t("config.pocs.agent.label")} value={value.projectAgent ?? ""} options={catalog.agents}
        placeholder={t("config.pocs.pick")} testId="setting-pocs-agent" onChange={(v) => set({ projectAgent: v || null })} />
      <PocsFieldNotes testId="setting-pocs-agent" missing={on && !value.projectAgent} problems={problems.agent} />
      <RefSelect label={t("config.pocs.tracker.label")} value={value.projectTracker ?? ""} options={catalog.trackers}
        placeholder={t("config.pocs.pick")} testId="setting-pocs-tracker" onChange={(v) => set({ projectTracker: v || null })} />
      <PocsFieldNotes testId="setting-pocs-tracker" missing={on && !value.projectTracker} problems={problems.tracker} />
      {targets.length === 0 && <span className="help" data-testid="setting-pocs-no-target">{t("config.pocs.targets.none")}</span>}
      <PocsFieldNotes testId="setting-pocs-targets" missing={on && targets.length === 0} problems={problems.targets} />
      {targets.map((target, i) => (
        <DrawerSection key={i} title={target.name || t("config.pocs.target.untitled", { number: i + 1 })} defaultOpen
          testId={`setting-pocs-target-${i}`}>
          <PocTargetFields target={target} index={i} catalog={catalog} enabled={value.enabled}
            problems={problems.target[i] ?? {}} onChange={(patch) => setAt(i, patch)} />
          <button type="button" className="btn" data-testid={`setting-pocs-target-${i}-remove`}
            onClick={() => set({ targets: targets.filter((_, j) => j !== i) })}>
            {t("config.pocs.target.remove")}
          </button>
        </DrawerSection>
      ))}
      <button type="button" className="btn" data-testid="setting-pocs-target-add"
        onClick={() => set({ targets: [...targets, newPocTarget()] })}>
        {t("config.pocs.target.add")}
      </button>
      <DrawerSection title={t("config.pocs.machine.title")} testId="setting-pocs-machine">
        <span className="help">{t("config.pocs.machine.help")}</span>
        <MachineIdentityFields value={value.machine} secrets={catalog.secrets} testPrefix="setting-pocs-machine"
          onChange={(machine) => set({ machine: machine.name || machine.email || machine.github || machine.gitlab || machine.azureDevops ? machine : null })} />
      </DrawerSection>
      <DrawerSection title={t("config.pocs.archive.title")} testId="setting-pocs-archive">
        <span className="help">{t("config.pocs.archive.help")}</span>
        <PocArchiveFields archive={archive} onChange={(patch) => set({ archive: { ...archive, ...patch } })} />
      </DrawerSection>
      <DrawerSection title={t("config.pocs.scan.title")} testId="setting-pocs-scan">
        <span className="help" data-testid="setting-pocs-scan-secret-fixed">{t("config.pocs.scan.secretFixed")}</span>
        <PocScanFields scan={scan} blockedRetentionDays={blockedRetentionDays}
          onScan={(patch) => set({ scan: { ...scan, ...patch } })}
          onRetention={(days) => set({ blockedRetentionDays: days })} />
      </DrawerSection>
      <DrawerSection title={t("config.pocs.variables.title")} testId="setting-pocs-variables">
        <span className="help">{t("config.pocs.variables.help")}</span>
        <NumberField label={t("config.pocs.variables.maxNames")} value={variables.maxNames} testId="setting-pocs-variables-maxNames"
          help={t("config.pocs.variables.maxNames.help")}
          onChange={(v) => set({ variables: { ...variables, maxNames: keep(v, variables.maxNames) } })} />
        <NumberField label={t("config.pocs.variables.maxValueKb")} value={variables.maxValueKb} testId="setting-pocs-variables-maxValueKb"
          help={t("config.pocs.variables.maxValueKb.help")}
          onChange={(v) => set({ variables: { ...variables, maxValueKb: keep(v, variables.maxValueKb) } })} />
      </DrawerSection>
      <DrawerSection title={t("config.pocs.gitops.title")} testId="setting-pocs-gitops">
        <span className="help">{t("config.pocs.gitops.help")}</span>
        <NumberField label={t("config.pocs.gitops.commitAttempts")} value={gitops.commitAttempts} testId="setting-pocs-gitops-commitAttempts"
          help={t("config.pocs.gitops.commitAttempts.help")}
          onChange={(v) => set({ gitops: { ...gitops, commitAttempts: keep(v, gitops.commitAttempts) } })} />
        <NumberField label={t("config.pocs.gitops.maxFolderFiles")} value={gitops.maxFolderFiles} testId="setting-pocs-gitops-maxFolderFiles"
          help={t("config.pocs.gitops.maxFolderFiles.help")}
          onChange={(v) => set({ gitops: { ...gitops, maxFolderFiles: keep(v, gitops.maxFolderFiles) } })} />
      </DrawerSection>
      <DrawerSection title={t("config.pocs.rollout.title")} testId="setting-pocs-rollout">
        <span className="help">{t("config.pocs.rollout.help")}</span>
        {ROLLOUT_FIELDS.map(({ key, label, help }) => (
          <NumberField key={key} label={t(label)} value={rollout[key]} help={t(help)} testId={`setting-pocs-rollout-${key}`}
            onChange={(v) => set({ rollout: { ...rollout, [key]: keep(v, rollout[key]) } })} />
        ))}
        <NumberField label={t("config.pocs.runWallTimeSeconds")} value={runWallTimeSeconds} testId="setting-pocs-runWallTimeSeconds"
          help={t("config.pocs.runWallTimeSeconds.help")}
          onChange={(v) => set({ runWallTimeSeconds: keep(v, runWallTimeSeconds) })} />
        <NumberField label={t("config.pocs.readinessPathMaxChars")} value={readinessPathMaxChars}
          testId="setting-pocs-readinessPathMaxChars" help={t("config.pocs.readinessPathMaxChars.help")}
          onChange={(v) => set({ readinessPathMaxChars: keep(v, readinessPathMaxChars) })} />
        <NumberField label={t("config.pocs.display.imageMaxKb")} value={display.imageMaxKb}
          testId="setting-pocs-display-imageMaxKb" help={t("config.pocs.display.imageMaxKb.help")}
          onChange={(v) => set({ display: { ...display, imageMaxKb: keep(v, display.imageMaxKb) } })} />
        <NumberField label={t("config.pocs.display.titleMaxChars")} value={display.titleMaxChars ?? POC_DISPLAY_DEFAULTS.titleMaxChars}
          testId="setting-pocs-display-titleMaxChars" help={t("config.pocs.display.titleMaxChars.help")}
          onChange={(v) => set({ display: { ...display, titleMaxChars: keep(v, display.titleMaxChars ?? POC_DISPLAY_DEFAULTS.titleMaxChars) } })} />
      </DrawerSection>
      <DrawerSection title={t("config.pocs.lifetime.title")} testId="setting-pocs-lifetime">
        <span className="help">{t("config.pocs.lifetime.help")}</span>
        {LIFETIME_FIELDS.map(({ key, label, help }) => (
          <NumberField key={key} label={t(label)} value={lifetime[key]} help={t(help)} testId={`setting-pocs-lifetime-${key}`}
            onChange={(v) => set({ lifetime: { ...lifetime, [key]: keep(v, lifetime[key]) } })} />
        ))}
      </DrawerSection>
    </>
  );
}

// Each field: its wire name, its label and the one-line reason the bound exists.
const ARCHIVE_FIELDS: { key: keyof PocArchiveSetting; label: TextKey; help: TextKey }[] = [
  { key: "maxZipMb", label: "config.pocs.archive.maxZipMb", help: "config.pocs.archive.maxZipMb.help" },
  { key: "maxUnpackedMb", label: "config.pocs.archive.maxUnpackedMb", help: "config.pocs.archive.maxUnpackedMb.help" },
  { key: "maxEntries", label: "config.pocs.archive.maxEntries", help: "config.pocs.archive.maxEntries.help" },
  { key: "maxRatio", label: "config.pocs.archive.maxRatio", help: "config.pocs.archive.maxRatio.help" },
  { key: "maxPathChars", label: "config.pocs.archive.maxPathChars", help: "config.pocs.archive.maxPathChars.help" },
  { key: "maxFileMb", label: "config.pocs.archive.maxFileMb", help: "config.pocs.archive.maxFileMb.help" },
  { key: "maxBinaryMb", label: "config.pocs.archive.maxBinaryMb", help: "config.pocs.archive.maxBinaryMb.help" },
  { key: "maxDockerfileKb", label: "config.pocs.archive.maxDockerfileKb", help: "config.pocs.archive.maxDockerfileKb.help" },
  { key: "mismatchRatioPercent", label: "config.pocs.archive.mismatchRatioPercent", help: "config.pocs.archive.mismatchRatioPercent.help" },
  { key: "mismatchFileLimit", label: "config.pocs.archive.mismatchFileLimit", help: "config.pocs.archive.mismatchFileLimit.help" },
];

const ROLLOUT_FIELDS: { key: keyof PocRolloutSetting; label: TextKey; help: TextKey }[] = [
  { key: "pollSeconds", label: "config.pocs.rollout.pollSeconds", help: "config.pocs.rollout.pollSeconds.help" },
  { key: "deadlineSeconds", label: "config.pocs.rollout.deadlineSeconds", help: "config.pocs.rollout.deadlineSeconds.help" },
  { key: "endMarginSeconds", label: "config.pocs.rollout.endMarginSeconds", help: "config.pocs.rollout.endMarginSeconds.help" },
  { key: "commitAllowanceSeconds", label: "config.pocs.rollout.commitAllowanceSeconds", help: "config.pocs.rollout.commitAllowanceSeconds.help" },
  { key: "addressWaitSeconds", label: "config.pocs.rollout.addressWaitSeconds", help: "config.pocs.rollout.addressWaitSeconds.help" }, // 2026-12-02-d5ff
];

const LIFETIME_FIELDS: { key: keyof PocLifetimeSetting; label: TextKey; help: TextKey }[] = [
  { key: "intervalSeconds", label: "config.pocs.lifetime.intervalSeconds", help: "config.pocs.lifetime.intervalSeconds.help" },
  { key: "extendDays", label: "config.pocs.lifetime.extendDays", help: "config.pocs.lifetime.extendDays.help" },
  { key: "maxOwnerExtensions", label: "config.pocs.lifetime.maxOwnerExtensions", help: "config.pocs.lifetime.maxOwnerExtensions.help" },
  { key: "unseenDeleteAfterDays", label: "config.pocs.lifetime.unseenDeleteAfterDays", help: "config.pocs.lifetime.unseenDeleteAfterDays.help" },
];

function PocArchiveFields({ archive, onChange }: { archive: PocArchiveSetting; onChange: (patch: Partial<PocArchiveSetting>) => void }) {
  const t = useT();
  return (
    <>
      {ARCHIVE_FIELDS.map(({ key, label, help }) => (
        <NumberField key={key} label={t(label)} value={archive[key]} help={t(help)} testId={`setting-pocs-archive-${key}`}
          onChange={(v) => onChange({ [key]: keep(v, archive[key]) })} />
      ))}
    </>
  );
}

function PocScanFields({ scan, blockedRetentionDays, onScan, onRetention }: {
  scan: PocScanSetting; blockedRetentionDays: number;
  onScan: (patch: Partial<PocScanSetting>) => void; onRetention: (days: number) => void;
}) {
  const t = useT();
  return (
    <>
      <TextField label={t("config.pocs.scan.osvImage")} value={scan.osvImage} mono testId="setting-pocs-scan-osvImage"
        placeholder={OSV_IMAGE_PLACEHOLDER} help={t("config.pocs.scan.osvImage.help")}
        onChange={(v) => onScan({ osvImage: v })} />
      <TextField label={t("config.pocs.scan.trivyImage")} value={scan.trivyImage ?? ""} mono testId="setting-pocs-scan-trivyImage"
        placeholder={TRIVY_IMAGE_PLACEHOLDER} help={t("config.pocs.scan.trivyImage.help")}
        onChange={(v) => onScan({ trivyImage: v })} />
      <NumberField label={t("config.pocs.scan.timeoutSeconds")} value={scan.timeoutSeconds} testId="setting-pocs-scan-timeoutSeconds"
        help={t("config.pocs.scan.timeoutSeconds.help")} onChange={(v) => onScan({ timeoutSeconds: keep(v, scan.timeoutSeconds) })} />
      <CheckField label={t("config.pocs.scan.unfixedCriticalBlock")} value={scan.unfixedCriticalBlock}
        testId="setting-pocs-scan-unfixedCriticalBlock" help={t("config.pocs.scan.unfixedCriticalBlock.help")}
        onChange={(v) => onScan({ unfixedCriticalBlock: v })} />
      <NumberField label={t("config.pocs.scan.secretMinConfidence")} value={scan.secretMinConfidence}
        testId="setting-pocs-scan-secretMinConfidence" help={t("config.pocs.scan.secretMinConfidence.help")}
        onChange={(v) => onScan({ secretMinConfidence: keep(v, scan.secretMinConfidence) })} />
      <NumberField label={t("config.pocs.blockedRetentionDays")} value={blockedRetentionDays}
        testId="setting-pocs-blockedRetentionDays" help={t("config.pocs.blockedRetentionDays.help")}
        onChange={(v) => onRetention(keep(v, blockedRetentionDays))} />
    </>
  );
}

// Each target field the server names: the field's wire name → the sentences placed there. A sentence on a field this
// form has no own place for is shown at the top of the target, so nothing refused stays only in the page's error line.
// 2026-12-01-ebf3c: target blocks the server no longer reads; a loaded target drops them, so the next save removes them.
const RETIRED_TARGET_BLOCKS = ["ingress", "auth", "network", "quota", "container"];

const PLACED_TARGET_FIELDS = ["name", "source_repo", "gitops_repo", "gitops_push_secret", "gateway", "agent_pool"];

function PocTargetFields({ target, index, catalog, enabled, problems, onChange }: {
  target: PocTargetSetting; index: number; catalog: PocsCatalog; enabled: boolean;
  problems: Record<string, string[]>; onChange: (patch: Partial<PocTargetSetting>) => void;
}) {
  const t = useT();
  const id = `setting-pocs-target-${index}`;
  const others = Object.entries(problems).filter(([field]) => !PLACED_TARGET_FIELDS.includes(field)).flatMap(([, s]) => s);
  const host = pocSourceHost(target.sourceRepo, catalog.connections, catalog.repos);
  return (
    <>
      <PocsFieldNotes testId={id} problems={others} />
      <TextField label={t("config.pocs.target.name")} info={t("config.pocs.target.name.info")} value={target.name} mono testId={`${id}-name`}
        help={t("config.pocs.target.name.help")} onChange={(v) => onChange({ name: v })} />
      <PocsFieldNotes testId={`${id}-name`} missing={enabled && !target.name.trim()} problems={problems.name} />
      <SourceRepoPicker label={t("config.pocs.target.sourceRepo")} info={t("config.pocs.target.sourceRepo.info")} help={t("config.pocs.target.sourceRepo.help")}
        value={target.sourceRepo} repos={catalog.repos} connections={catalog.connections} testId={`${id}-source`}
        notes={<PocsFieldNotes testId={`${id}-source`} missing={enabled && !target.sourceRepo.trim()} problems={problems.source_repo} />}
        onChange={(v) => onChange({ sourceRepo: v })} />
      {/* 2026-12-01-ebf3a: the template and the PoCs' files may live in another repo, on another host. */}
      <SourceRepoPicker label={t("config.pocs.target.gitopsRepo")} info={t("config.pocs.target.gitopsRepo.info")} help={t("config.pocs.target.gitopsRepo.help")}
        value={target.gitopsRepo ?? ""} repos={catalog.repos} connections={catalog.connections} testId={`${id}-gitops`}
        notes={<PocsFieldNotes testId={`${id}-gitops`} problems={problems.gitops_repo} />}
        onChange={(v) => onChange({ gitopsRepo: v || null })} />
      {/* 2026-12-01-d644b: the token the GitOps writes push with; the connection's token stays the read credential. */}
      <SelectField label={t("config.pocs.target.gitopsPushSecret")} info={t("config.pocs.target.gitopsPushSecret.info")}
        value={target.gitopsPushSecret ?? ""} options={catalog.secrets.map((s) => s.id)} placeholder={t("config.pocs.target.gitopsPushSecret.none")}
        testId={`${id}-gitops-push-secret`} help={t("config.pocs.target.gitopsPushSecret.help")}
        onChange={(v) => onChange({ gitopsPushSecret: v || null })} />
      <PocsFieldNotes testId={`${id}-gitops-push-secret`} problems={problems.gitops_push_secret} />
      <TextField label={t("config.pocs.target.root")} info={t("config.pocs.target.root.info")} value={target.root} mono testId={`${id}-root`}
        help={t("config.pocs.target.root.help")} onChange={(v) => onChange({ root: v })} />
      <TextField label={t("config.pocs.target.deployRoot")} info={t("config.pocs.target.deployRoot.info")} value={target.deployRoot} mono testId={`${id}-deploy-root`}
        help={t("config.pocs.target.deployRoot.help")} onChange={(v) => onChange({ deployRoot: v })} />
      <TextField label={t("config.pocs.target.templatePath")} info={t("config.pocs.target.templatePath.info")} value={target.templatePath} mono testId={`${id}-template`}
        onChange={(v) => onChange({ templatePath: v })} />
      <TextField label={t("config.pocs.target.domainPattern")} info={t("config.pocs.target.domainPattern.info")} value={target.domainPattern ?? ""} mono testId={`${id}-domain`}
        placeholder={DOMAIN_PLACEHOLDER} help={t("config.pocs.target.domainPattern.help")}
        onChange={(v) => onChange({ domainPattern: v || null })} />
      {/* 2026-12-01-ebf3c: the Gateway the starter's HTTPRoute attaches to; needed only when Install writes the starter. */}
      <TextField label={t("config.pocs.target.gatewayName")} info={t("config.pocs.target.gatewayName.info")} value={target.gateway?.name ?? ""} mono
        testId={`${id}-gateway-name`} help={t("config.pocs.target.gatewayName.help")}
        onChange={(v) => onChange({ gateway: { name: v.trim() || null, namespace: target.gateway?.namespace ?? null } })} />
      <TextField label={t("config.pocs.target.gatewayNamespace")} info={t("config.pocs.target.gatewayNamespace.info")} value={target.gateway?.namespace ?? ""} mono
        testId={`${id}-gateway-namespace`} onChange={(v) => onChange({ gateway: { name: target.gateway?.name ?? null, namespace: v.trim() || null } })} />
      <PocsFieldNotes testId={`${id}-gateway`} problems={problems.gateway} />
      <NumberField label={t("config.pocs.target.lifetime")} info={t("config.pocs.target.lifetime.info")} value={target.lifetimeDays} testId={`${id}-lifetime`}
        onChange={(v) => onChange({ lifetimeDays: keep(v, target.lifetimeDays) })} />
      <ReminderDaysField value={target.reminderDays} testId={`${id}-reminders`} onChange={(v) => onChange({ reminderDays: v })} />
      <NumberField label={t("config.pocs.target.limit")} info={t("config.pocs.target.limit.info")} value={target.perPersonLimit} testId={`${id}-limit`}
        help={t("config.pocs.target.limit.help")} onChange={(v) => onChange({ perPersonLimit: keep(v, target.perPersonLimit) })} />
      <PocRegistryFields registry={target.registry} host={host} secrets={catalog.secrets} testId={`${id}-registry`}
        onChange={(registry) => onChange({ registry })} />
      <PocBuildFields target={target} host={host} enabled={enabled} testId={`${id}-build`} problems={problems.agent_pool}
        onChange={onChange} />
      <PocSecretsFields secrets={target.secrets} testId={`${id}-secrets`} onChange={(secrets) => onChange({ secrets })} />
      <PocTemplateCheckPanel target={target} testId={`${id}-template`} />
      <PocArgoFields argo={target.argo} target={target.name} secrets={catalog.secrets} testId={id} onChange={(argo) => onChange({ argo })} />
    </>
  );
}

// Typed as text so "14, " can be typed through; a part that is not a whole number is left out of the value.
function ReminderDaysField({ value, testId, onChange }: { value: number[]; testId: string; onChange: (v: number[]) => void }) {
  const t = useT();
  const [raw, setRaw] = useState(value.join(", "));
  return (
    <TextField label={t("config.pocs.target.reminders")} info={t("config.pocs.target.reminders.info")} value={raw} mono testId={testId}
      help={t("config.pocs.target.reminders.help")}
      onChange={(text) => {
        setRaw(text);
        onChange(text.split(",").map((part) => part.trim()).filter((part) => /^\d+$/.test(part)).map(Number));
      }} />
  );
}

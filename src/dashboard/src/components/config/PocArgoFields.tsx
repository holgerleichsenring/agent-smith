"use client";

import type { PocArgoSetting, StudioEntity } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { DraftCheckPanel } from "./DraftCheckPanel";
import { DrawerSection, NumberField, SelectField, TextField, keep } from "./formFields";

// 2026-11-23-c81ec: the Argo CD a target's PoC runs follow their rollouts on. The role token is a secret the dashboard
// never sees; Test connection reads its expiry on the server and shows it as a step. The server refuses what
// PocArgoConfig.Problems() names. 2026-11-30-c7d6: the block is optional — untouched it is sent as null.
// 2026-12-01-f674: read-only status — the operator's app-of-apps deploys each PoC's file, so the ApplicationSet fields
// are gone; http to any host is accepted, and the URL's (i) and Test connection say what it costs.
// 2026-12-02-d5ff: the section says it is optional; a url without a token is saved and counts as not connected.

export const ARGO_URL_PLACEHOLDER = "https://argocd.example.internal";

/** The server's defaults (PocArgoConfig). A target without an argo block shows these; the URL, token and project have
 *  none. */
export function newPocArgo(): PocArgoSetting {
  return { url: "", tokenSecret: "", project: "", tokenWarnDays: 14 };
}

/** Whether the block holds nothing but the defaults: such a block is no block, and is sent as null. */
export function isUnsetPocArgo(argo: PocArgoSetting): boolean {
  const defaults = newPocArgo();
  return (Object.keys(defaults) as (keyof PocArgoSetting)[]).every((key) => (argo[key] ?? null) === defaults[key]);
}

export function PocArgoFields({ argo, target, secrets, testId, onChange }: {
  argo: PocArgoSetting | null | undefined; target: string; secrets: StudioEntity[]; testId: string;
  onChange: (argo: PocArgoSetting | null) => void;
}) {
  const t = useT();
  const value = pick({ ...newPocArgo(), ...argo });
  const set = (patch: Partial<PocArgoSetting>) => {
    const next = { ...value, ...patch };
    onChange(isUnsetPocArgo(next) ? null : next);
  };
  return (
    <DrawerSection title={t("config.pocs.argo.title")} testId={`${testId}-argo`}>
      <span className="help">{t("config.pocs.argo.help")}</span>
      <TextField label={t("config.pocs.argo.url")} info={t("config.pocs.argo.url.info")} value={value.url} mono testId={`${testId}-argo-url`}
        placeholder={ARGO_URL_PLACEHOLDER} help={t("config.pocs.argo.url.help")} onChange={(v) => set({ url: v.trim() })} />
      <SelectField label={t("config.pocs.argo.tokenSecret")} info={t("config.pocs.argo.tokenSecret.info")} value={value.tokenSecret} options={secrets.map((s) => s.id)}
        placeholder={t("config.pocs.pick")} testId={`${testId}-argo-token-secret`} help={t("config.pocs.argo.tokenSecret.help")}
        onChange={(v) => set({ tokenSecret: v })} />
      <TextField label={t("config.pocs.argo.project")} info={t("config.pocs.argo.project.info")} value={value.project} mono testId={`${testId}-argo-project`}
        help={t("config.pocs.argo.project.help")} onChange={(v) => set({ project: v.trim() })} />
      <NumberField label={t("config.pocs.argo.tokenWarnDays")} info={t("config.pocs.argo.tokenWarnDays.info")} value={value.tokenWarnDays} testId={`${testId}-argo-token-warn-days`}
        help={t("config.pocs.argo.tokenWarnDays.help")} onChange={(v) => set({ tokenWarnDays: keep(v, value.tokenWarnDays) })} />
      <DraftCheckPanel kind="poc-argo" target={target} draft={value} label={t("config.pocs.argo.test")}
        help={t("config.pocs.argo.test.help")} testId={`${testId}-argo-check`} />
    </DrawerSection>
  );
}

/** Only the four keys the server reads: a block loaded before 2026-12-01-f674 may still carry the retired ones. */
function pick(argo: PocArgoSetting): PocArgoSetting {
  return { url: argo.url, tokenSecret: argo.tokenSecret, project: argo.project, tokenWarnDays: argo.tokenWarnDays };
}

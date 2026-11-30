"use client";

import type { PocArgoSetting, StudioEntity } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { DraftCheckPanel } from "./DraftCheckPanel";
import { CheckField, DrawerSection, NumberField, SelectField, TextField, keep } from "./formFields";

// 2026-11-23-c81ec: the Argo CD that deploys a target's PoC folders through one ApplicationSet, which Install upserts.
// The role token is a secret the dashboard never sees; Test connection reads its expiry on the server and shows it as a
// step, with the ApplicationSet as it is on Argo CD now. The server refuses what PocArgoConfig.Problems() names.
// 2026-11-30-c7d6: the block is optional — untouched it is sent as null — and with "Install the ApplicationSet" off the
// cluster's own app-of-apps deploys the folders, so the ApplicationSet's fields are hidden.

export const ARGO_URL_PLACEHOLDER = "https://argocd.example.internal";
export const ARGO_REPO_URL_PLACEHOLDER = "https://git.example.internal/platform/poc-source.git";

/** The server's defaults (PocArgoConfig). A target without an argo block shows these; the URL, token, project and
 *  repository have none. */
export function newPocArgo(): PocArgoSetting {
  return {
    url: "", tokenSecret: "", project: "", namespace: "argocd", destinationServer: "https://kubernetes.default.svc",
    repoUrl: "", installApplicationSet: true, applicationSet: null, tokenWarnDays: 14, generatorRequeueSeconds: 30,
  };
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
  const value = { ...newPocArgo(), ...argo };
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
      <CheckField label={t("config.pocs.argo.installApplicationSet")} info={t("config.pocs.argo.installApplicationSet.info")}
        value={value.installApplicationSet} testId={`${testId}-argo-install-application-set`}
        help={t("config.pocs.argo.installApplicationSet.help")} onChange={(v) => set({ installApplicationSet: v })} />
      {value.installApplicationSet && <ApplicationSetFields value={value} target={target} testId={testId} set={set} />}
      <NumberField label={t("config.pocs.argo.tokenWarnDays")} info={t("config.pocs.argo.tokenWarnDays.info")} value={value.tokenWarnDays} testId={`${testId}-argo-token-warn-days`}
        help={t("config.pocs.argo.tokenWarnDays.help")} onChange={(v) => set({ tokenWarnDays: keep(v, value.tokenWarnDays) })} />
      <DraftCheckPanel kind="poc-argo" target={target} draft={value} label={t("config.pocs.argo.test")}
        help={t("config.pocs.argo.test.help")} testId={`${testId}-argo-check`} />
    </DrawerSection>
  );
}

/** The keys the ApplicationSet Install writes is rendered from; shown only while Install writes it. */
function ApplicationSetFields({ value, target, testId, set }: {
  value: PocArgoSetting; target: string; testId: string; set: (patch: Partial<PocArgoSetting>) => void;
}) {
  const t = useT();
  return (
    <>
      <TextField label={t("config.pocs.argo.namespace")} info={t("config.pocs.argo.namespace.info")} value={value.namespace} mono testId={`${testId}-argo-namespace`}
        help={t("config.pocs.argo.namespace.help")} onChange={(v) => set({ namespace: v.trim() })} />
      <TextField label={t("config.pocs.argo.destinationServer")} info={t("config.pocs.argo.destinationServer.info")} value={value.destinationServer} mono
        testId={`${testId}-argo-destination-server`} help={t("config.pocs.argo.destinationServer.help")}
        onChange={(v) => set({ destinationServer: v.trim() })} />
      <TextField label={t("config.pocs.argo.repoUrl")} info={t("config.pocs.argo.repoUrl.info")} value={value.repoUrl} mono testId={`${testId}-argo-repo-url`}
        placeholder={ARGO_REPO_URL_PLACEHOLDER} help={t("config.pocs.argo.repoUrl.help")}
        onChange={(v) => set({ repoUrl: v.trim() })} />
      <TextField label={t("config.pocs.argo.applicationSet")} info={t("config.pocs.argo.applicationSet.info")} value={value.applicationSet ?? ""} mono
        testId={`${testId}-argo-application-set`} placeholder={`pocs-${target || "<target>"}`}
        help={t("config.pocs.argo.applicationSet.help")} onChange={(v) => set({ applicationSet: v.trim() || null })} />
      <NumberField label={t("config.pocs.argo.generatorRequeueSeconds")} info={t("config.pocs.argo.generatorRequeueSeconds.info")} value={value.generatorRequeueSeconds}
        testId={`${testId}-argo-generator-requeue-seconds`} help={t("config.pocs.argo.generatorRequeueSeconds.help")}
        onChange={(v) => set({ generatorRequeueSeconds: keep(v, value.generatorRequeueSeconds) })} />
    </>
  );
}

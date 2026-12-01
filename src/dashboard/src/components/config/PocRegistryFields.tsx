"use client";

import type { PocRegistrySetting, StudioEntity } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { DrawerSection, SelectField, TextField } from "./formFields";
import type { PocSourceHost } from "./pocSourceHost";

// 2026-11-23-933de: a PoC target's container registry — where its images live. 2026-12-01-3515a: codeably holds no
// registry credential (the pipeline's push job signs in, the cluster pulls by itself), so the section only names the
// login server and the repository prefix; the server refuses what PocRegistryConfig.Problems() names. 2026-12-01-ebf3b:
// on Azure DevOps (or an unknown host) also the push user and the catalog secret Install hands the pipeline.

export const LOGIN_SERVER_PLACEHOLDER = "pocregistry.azurecr.io";

/** A new registry block carries the server's default prefix; the login server has none. */
export function newPocRegistry(): PocRegistrySetting {
  return { loginServer: "", repository: "pocs" };
}

export function PocRegistryFields({ registry, host, secrets, testId, onChange }: {
  registry: PocRegistrySetting | null; host: PocSourceHost | null; secrets: StudioEntity[]; testId: string;
  onChange: (registry: PocRegistrySetting) => void;
}) {
  const t = useT();
  const value = registry ?? newPocRegistry();
  const set = (patch: Partial<PocRegistrySetting>) => onChange({ ...value, ...patch });
  return (
    <DrawerSection title={t("config.pocs.registry.title")} defaultOpen testId={testId}>
      <span className="help">{t("config.pocs.registry.help")}</span>
      <TextField label={t("config.pocs.registry.loginServer")} info={t("config.pocs.registry.loginServer.info")} value={value.loginServer} mono testId={`${testId}-login-server`}
        placeholder={LOGIN_SERVER_PLACEHOLDER} help={t("config.pocs.registry.loginServer.help")}
        onChange={(v) => set({ loginServer: v.trim() })} />
      <TextField label={t("config.pocs.registry.repository")} info={t("config.pocs.registry.repository.info")} value={value.repository} mono testId={`${testId}-repository`}
        help={t("config.pocs.registry.repository.help")} onChange={(v) => set({ repository: v.trim() })} />
      {(host === "azuredevops" || host === null) && (
        <>
          <TextField label={t("config.pocs.registry.pushUser")} info={t("config.pocs.registry.pushUser.info")} value={value.pushUser ?? ""} mono
            testId={`${testId}-push-user`} help={t("config.pocs.registry.pushUser.help")} onChange={(v) => set({ pushUser: v.trim() || null })} />
          <SelectField label={t("config.pocs.registry.pushPassword")} info={t("config.pocs.registry.pushPassword.info")} value={value.pushPassword ?? ""}
            options={secrets.map((s) => s.id)} placeholder={t("config.pocs.pick")} testId={`${testId}-push-password`}
            help={t("config.pocs.registry.pushPassword.help")} onChange={(v) => set({ pushPassword: v || null })} />
        </>
      )}
    </DrawerSection>
  );
}

"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import type { PocDetail } from "@/lib/pocsApi";
import { InfoTip } from "@/components/config/InfoTip";
import { PocPicture } from "../PocPicture";
import { mayEditHeader } from "./PocHeader";
import { PocImageSetting } from "./PocImageSetting";
import { EditPencil, PocNamingSetting, type NamingEdit } from "./PocNamingSetting";

// 2026-12-02-765fd: the Settings tab — a left list of plain anchors and its sections in that order: Variables,
// Readiness, Name and address, Image, Lifetime and, at the end, the danger zone. The page hands each section in, so each
// component still lives once; this tab adds the order, the anchors and the naming and picture sections that left the header.

export type SettingsSection = "variables" | "readiness" | "naming" | "image" | "lifetime" | "danger";

const SECTIONS: { id: SettingsSection; label: TextKey }[] = [
  { id: "variables", label: "pocs.settings.variables" }, { id: "readiness", label: "pocs.settings.readiness" },
  { id: "naming", label: "pocs.settings.naming" }, { id: "image", label: "pocs.settings.image" },
  { id: "lifetime", label: "pocs.settings.lifetime" }, { id: "danger", label: "pocs.settings.danger" },
];

export function SettingsTab({ sections }: { sections: Partial<Record<SettingsSection, React.ReactNode>> }) {
  const t = useT();
  const shown = SECTIONS.filter((section) => sections[section.id]);
  return (
    <div className="poc-tab-panel poc-settings" data-testid="poc-tab-panel-settings">
      <nav className="poc-settings-nav" aria-label={t("pocs.tabs.settings")} data-testid="poc-settings-nav">
        {shown.map((section) => (
          <a key={section.id} href={`#poc-settings-${section.id}`} data-testid={`poc-settings-nav-${section.id}`}>{t(section.label)}</a>
        ))}
      </nav>
      <div className="poc-settings-body">
        {shown.map((section) => (
          <div key={section.id} id={`poc-settings-${section.id}`} className="poc-settings-section" data-testid={`poc-settings-${section.id}`}>
            {sections[section.id]}
          </div>
        ))}
      </div>
    </div>
  );
}

/** Name and address: the title and the address each with its pencil, and the fixed technical name. */
export function NamingSection({ poc, onChanged }: { poc: PocDetail; onChanged: () => void }) {
  const t = useT();
  const [editing, setEditing] = useState<NamingEdit | null>(null);
  const edit = mayEditHeader(poc);
  return (
    <section className="poc-box" data-testid="poc-settings-naming-box">
      <h2>{t("pocs.settings.naming")}</h2>
      <dl className="poc-kv">
        <div>
          <dt>{t("pocs.settings.naming.title")}</dt>
          <dd>{poc.title}{edit && <EditPencil label={t("pocs.naming.editTitle")} onClick={() => setEditing("title")} testId="poc-naming-edit-title" />}</dd>
        </div>
        <div>
          <dt>{t("pocs.settings.naming.address")}</dt>
          <dd className="mono">{poc.host ?? poc.address}{edit && <EditPencil label={t("pocs.naming.editAddress")} onClick={() => setEditing("address")} testId="poc-naming-edit-address" />}</dd>
        </div>
        <div>
          <dt>{t("pocs.naming.key.label")}</dt>
          <dd className="poc-key-inline" data-testid="poc-detail-key">
            <span className="mono">{poc.name}</span>{" "}<InfoTip text={t("pocs.naming.key.info")} label={t("pocs.naming.key.label")} />
          </dd>
        </div>
      </dl>
      {editing && (
        <PocNamingSetting key={`${editing}/${poc.title}/${poc.address}`} poc={poc} editing={editing}
          onClose={() => setEditing(null)} onChanged={onChanged} />
      )}
    </section>
  );
}

/** Image: the PoC's picture, with the way to give or take it for who may edit the PoC. */
export function ImageSection({ poc, onChanged }: { poc: PocDetail; onChanged: () => void }) {
  const t = useT();
  const picture = <PocPicture pocId={poc.id} version={poc.imageVersion} name={poc.title} size={64} className="poc-pic" />;
  return (
    <section className="poc-box" data-testid="poc-settings-image-box">
      <h2>{t("pocs.settings.image")}</h2>
      {mayEditHeader(poc)
        ? <PocImageSetting pocId={poc.id} hasImage={!!poc.imageVersion} onChanged={onChanged}>{picture}</PocImageSetting>
        : picture}
    </section>
  );
}

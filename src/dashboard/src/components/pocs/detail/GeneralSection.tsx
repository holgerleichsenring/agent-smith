"use client";

import { useState, type ReactNode } from "react";
import { useT } from "@/hooks/useT";
import type { PocDetail } from "@/lib/pocsApi";
import { InfoTip } from "@/components/config/InfoTip";
import { PocPicture } from "../PocPicture";
import { mayEditHeader } from "./PocHeader";
import { PocImageSetting } from "./PocImageSetting";
import { EditPencil, PocNamingSetting, type NamingEdit } from "./PocNamingSetting";

// 2026-12-02-765fd: the Settings tab's naming and picture sections. 2026-12-02-29a3a: General, the first of the Settings
// sections — one card with the picture left of the name and address (title, address, the fixed technical name), and the
// lifetime as a row card under it. The page hands the lifetime in, so LifetimePanel still lives once.

export function GeneralSection({ poc, onChanged, lifetime }: { poc: PocDetail; onChanged: () => void; lifetime: ReactNode }) {
  return (
    <div className="poc-tab-panel" data-testid="poc-section-general">
      <section className="poc-box poc-general" data-testid="poc-general-box">
        <PictureSetting poc={poc} onChanged={onChanged} />
        <NamingSetting poc={poc} onChanged={onChanged} />
      </section>
      {lifetime}
    </div>
  );
}

/** Name and address: the title and the address each with its pencil, and the fixed technical name. */
function NamingSetting({ poc, onChanged }: { poc: PocDetail; onChanged: () => void }) {
  const t = useT();
  const [editing, setEditing] = useState<NamingEdit | null>(null);
  const edit = mayEditHeader(poc);
  return (
    <div className="poc-general-naming" data-testid="poc-settings-naming-box">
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
    </div>
  );
}

/** The PoC's picture, with the way to give or take it for who may edit the PoC. */
function PictureSetting({ poc, onChanged }: { poc: PocDetail; onChanged: () => void }) {
  const picture = <PocPicture pocId={poc.id} version={poc.imageVersion} name={poc.title} size={112} className="poc-pic" />;
  return (
    <div className="poc-general-picture" data-testid="poc-settings-image-box">
      {mayEditHeader(poc)
        ? <PocImageSetting pocId={poc.id} hasImage={!!poc.imageVersion} onChanged={onChanged}>{picture}</PocImageSetting>
        : picture}
    </div>
  );
}

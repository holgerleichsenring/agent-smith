"use client";

import { useRef, useState } from "react";
import { useT } from "@/hooks/useT";
import { deletePocImage, putPocImage } from "@/lib/pocsApi";
import { actRefusal } from "./actRefusal";

// 2026-12-01-b518c: the owner (or a pocs.admin holder) gives the PoC a picture — PNG, JPEG or WebP, sent as it is — or
// takes it away; the server's refusal (kind, size) shows as its sentence. Shown only to a caller who may act on the PoC.

export function PocImageSetting({ pocId, hasImage, onChanged }: { pocId: number; hasImage: boolean; onChanged: () => void }) {
  const t = useT();
  const input = useRef<HTMLInputElement>(null);
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  const run = async (work: () => Promise<unknown>) => {
    setBusy(true);
    setRefusal(null);
    try {
      await work();
      onChanged();
    } catch (err) {
      setRefusal(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };
  const chosen = (file: File | undefined) => file && void run(() => putPocImage(pocId, file));
  return (
    <div className="poc-image-setting" data-testid="poc-image-setting">
      <input ref={input} type="file" accept="image/png,image/jpeg,image/webp" hidden data-testid="poc-image-file"
        onChange={(e) => { chosen(e.target.files?.[0]); e.target.value = ""; }} />
      <button type="button" className="btn" disabled={busy} onClick={() => input.current?.click()} data-testid="poc-image-choose">
        {hasImage ? t("pocs.image.replace") : t("pocs.image.add")}
      </button>
      {hasImage && (
        <button type="button" className="btn" disabled={busy} onClick={() => void run(() => deletePocImage(pocId))}
          data-testid="poc-image-remove">{t("pocs.image.remove")}</button>
      )}
      {refusal && <div className="poc-refusal" role="alert" data-testid="poc-image-refusal">{refusal}</div>}
    </div>
  );
}

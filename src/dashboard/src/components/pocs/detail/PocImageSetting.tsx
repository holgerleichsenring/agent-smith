"use client";

import { useRef, useState, type ReactNode } from "react";
import { Pencil, Plus, Trash2 } from "lucide-react";
import { useT } from "@/hooks/useT";
import { deletePocImage, putPocImage } from "@/lib/pocsApi";
import { actRefusal } from "./actRefusal";

// 2026-12-01-b518c: the owner (or a pocs.admin holder) gives the PoC a picture — PNG, JPEG or WebP, sent as it is — or
// takes it away; the server's refusal (kind, size) shows as its sentence. Shown only to a caller who may act on the PoC.
// 2026-12-01-e317: small icon buttons on the picture's corner instead of text buttons beneath it — a "+" without a
// picture, a pencil (choose another) and a bin (remove, after a small confirm) with one.

export function PocImageSetting({ pocId, hasImage, onChanged, children }: {
  pocId: number; hasImage: boolean; onChanged: () => void; children: ReactNode;
}) {
  const t = useT();
  const input = useRef<HTMLInputElement>(null);
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  const run = async (work: () => Promise<unknown>) => {
    setBusy(true);
    setRefusal(null);
    try {
      await work();
      setConfirming(false);
      onChanged();
    } catch (err) {
      setRefusal(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };
  const chosen = (file: File | undefined) => file && void run(() => putPocImage(pocId, file));
  const choose = () => input.current?.click();
  const add = t("pocs.image.add");
  const replace = t("pocs.image.replace");
  const remove = t("pocs.image.remove");
  return (
    <div className="poc-image-setting" data-testid="poc-image-setting">
      <div className="poc-pic-frame">
        {children}
        <div className="poc-pic-tools">
          {hasImage ? (
            <>
              <button type="button" className="poc-pic-tool" aria-label={replace} title={replace} disabled={busy}
                onClick={choose} data-testid="poc-image-choose">
                <Pencil size={13} aria-hidden="true" />
              </button>
              <button type="button" className="poc-pic-tool" aria-label={remove} title={remove} disabled={busy}
                aria-expanded={confirming} onClick={() => setConfirming(!confirming)} data-testid="poc-image-remove">
                <Trash2 size={13} aria-hidden="true" />
              </button>
            </>
          ) : (
            <button type="button" className="poc-pic-tool" aria-label={add} title={add} disabled={busy}
              onClick={choose} data-testid="poc-image-add">
              <Plus size={13} aria-hidden="true" />
            </button>
          )}
        </div>
      </div>
      <input ref={input} type="file" accept="image/png,image/jpeg,image/webp" hidden data-testid="poc-image-file"
        onChange={(e) => { chosen(e.target.files?.[0]); e.target.value = ""; }} />
      {confirming && hasImage && (
        <div className="poc-pic-confirm" role="group" aria-label={remove} data-testid="poc-image-remove-confirm">
          <span>{t("pocs.image.removeAsk")}</span>
          <button type="button" className="btn sm danger" disabled={busy} onClick={() => void run(() => deletePocImage(pocId))}
            data-testid="poc-image-remove-yes">{t("pocs.image.removeYes")}</button>
          <button type="button" className="btn sm" disabled={busy} onClick={() => setConfirming(false)}
            data-testid="poc-image-remove-no">{t("pocs.image.removeNo")}</button>
        </div>
      )}
      {refusal && <div className="poc-refusal" role="alert" data-testid="poc-image-refusal">{refusal}</div>}
    </div>
  );
}

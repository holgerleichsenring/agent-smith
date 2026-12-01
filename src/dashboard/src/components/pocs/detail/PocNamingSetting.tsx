"use client";

import { useState } from "react";
import { Pencil } from "lucide-react";
import { useT } from "@/hooks/useT";
import { putPocAddress, putPocTitle, type PocDetail } from "@/lib/pocsApi";
import { AddressField } from "../naming/AddressField";
import { TitleField } from "../naming/TitleField";
import { useAddressCheck } from "../naming/useAddressCheck";
import { actRefusal } from "./actRefusal";

// 2026-12-01-b518d: who may act on a PoC renames it or moves it to another address. A new address of a deployed PoC is
// committed by a poc-apply run (the page reads itself again and follows it); the key never changes.
// 2026-12-01-e317: the header holds which one is open — a pencil beside the title and one beside the address open it.

export type NamingEdit = "title" | "address";

/** 2026-12-01-e317: the small pencil beside what it edits; its label is its name for a screen reader and its tooltip. */
export function EditPencil({ label, onClick, testId }: { label: string; onClick: () => void; testId: string }) {
  return (
    <button type="button" className="poc-edit" aria-label={label} title={label} onClick={onClick} data-testid={testId}>
      <Pencil size={15} aria-hidden="true" />
    </button>
  );
}

export function PocNamingSetting({ poc, editing, onClose, onChanged }: {
  poc: PocDetail; editing: NamingEdit; onClose: () => void; onChanged: () => void;
}) {
  const t = useT();
  const [title, setTitle] = useState(poc.title);
  const [address, setAddress] = useState(poc.address);
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  const check = useAddressCheck(editing === "address" ? poc.target : "", address, poc.id);
  const save = async () => {
    setBusy(true);
    setRefusal(null);
    try {
      if (editing === "title") await putPocTitle(poc.id, title.trim());
      else await putPocAddress(poc.id, address.trim());
      onClose();
      onChanged();
    } catch (err) {
      setRefusal(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };
  const blocked = busy || (editing === "title" ? title.trim() === "" : address.trim() === "" || check?.available === false);
  return (
    <div className="poc-naming poc-naming-open" data-testid="poc-naming">
      {editing === "title"
        ? <TitleField id="poc-naming-title" value={title} onChange={setTitle} testId="poc-naming-title" />
        : <AddressField id="poc-naming-address" value={address} onChange={setAddress} check={check} testId="poc-naming-address" />}
      <div className="poc-bar">
        <button type="button" className="btn primary" disabled={blocked} onClick={() => void save()} data-testid="poc-naming-save">{t("pocs.naming.save")}</button>
        <button type="button" className="btn" disabled={busy} onClick={onClose} data-testid="poc-naming-cancel">{t("pocs.naming.cancel")}</button>
      </div>
      {refusal && <div className="poc-refusal" role="alert" data-testid="poc-naming-refusal">{refusal}</div>}
    </div>
  );
}

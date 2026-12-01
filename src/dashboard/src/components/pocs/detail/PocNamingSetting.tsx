"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import { putPocAddress, putPocTitle, type PocDetail } from "@/lib/pocsApi";
import { AddressField } from "../naming/AddressField";
import { TitleField } from "../naming/TitleField";
import { useAddressCheck } from "../naming/useAddressCheck";
import { actRefusal } from "./actRefusal";

// 2026-12-01-b518d: who may act on a PoC renames it or moves it to another address. A new address of a deployed PoC is
// committed by a poc-apply run (the page reads itself again and follows it); the key never changes.

type Editing = "title" | "address" | null;

export function PocNamingSetting({ poc, onChanged }: { poc: PocDetail; onChanged: () => void }) {
  const t = useT();
  const [editing, setEditing] = useState<Editing>(null);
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
      setEditing(null);
      onChanged();
    } catch (err) {
      setRefusal(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };
  if (editing === null) {
    return (
      <div className="poc-naming" data-testid="poc-naming">
        <button type="button" className="btn" onClick={() => setEditing("title")} data-testid="poc-naming-edit-title">{t("pocs.naming.editTitle")}</button>
        <button type="button" className="btn" onClick={() => setEditing("address")} data-testid="poc-naming-edit-address">{t("pocs.naming.editAddress")}</button>
      </div>
    );
  }
  const blocked = busy || (editing === "title" ? title.trim() === "" : address.trim() === "" || check?.available === false);
  return (
    <div className="poc-naming poc-naming-open" data-testid="poc-naming">
      {editing === "title"
        ? <TitleField id="poc-naming-title" value={title} onChange={setTitle} testId="poc-naming-title" />
        : <AddressField id="poc-naming-address" value={address} onChange={setAddress} check={check} testId="poc-naming-address" />}
      <div className="poc-bar">
        <button type="button" className="btn primary" disabled={blocked} onClick={() => void save()} data-testid="poc-naming-save">{t("pocs.naming.save")}</button>
        <button type="button" className="btn" disabled={busy} onClick={() => setEditing(null)} data-testid="poc-naming-cancel">{t("pocs.naming.cancel")}</button>
      </div>
      {refusal && <div className="poc-refusal" role="alert" data-testid="poc-naming-refusal">{refusal}</div>}
    </div>
  );
}

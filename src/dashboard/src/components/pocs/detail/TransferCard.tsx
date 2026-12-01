"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import type { PocDetail } from "@/lib/pocsApi";
import { TransferDialog } from "./TransferDialog";

// 2026-12-01-bfd2b: the hand-over card in the right rail, above the danger zone — only for an admin (mayTransfer). One
// line on what happens and a button that turns the card into the dialog in place, as the danger zone does for delete.

export function TransferCard({ poc, onDone }: { poc: PocDetail; onDone: () => void }) {
  const t = useT();
  const [open, setOpen] = useState(false);
  if (!poc.mayTransfer) return null;
  if (open) return <TransferDialog poc={poc} onClose={() => setOpen(false)} onDone={onDone} />;
  return (
    <section className="poc-box poc-transfer" aria-labelledby="poc-transfer-card-title" data-testid="poc-transfer-card">
      <h2 id="poc-transfer-card-title">{t("pocs.transfer.title")}</h2>
      <p>{t("pocs.transfer.help")}</p>
      <button type="button" className="btn" data-testid="poc-transfer-open" onClick={() => setOpen(true)}>
        {t("pocs.transfer.open")}
      </button>
    </section>
  );
}

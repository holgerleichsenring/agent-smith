"use client";

import { useId, useState } from "react";
import { useT } from "@/hooks/useT";

// 2026-11-30-4b84c: an (i) beside a field's label. Hover, focus or a click opens the text, Escape, blur or leaving
// closes it; the text is the button's accessible description, so a screen reader reads it without opening it.

export function InfoTip({ text, label }: { text: string; label: string }) {
  const t = useT();
  const id = useId();
  const [open, setOpen] = useState(false);
  return (
    <span className="infotip" onMouseEnter={() => setOpen(true)} onMouseLeave={() => setOpen(false)}>
      <button type="button" className="infotip-i" aria-label={t("config.info.aria", { label })} aria-describedby={id}
        aria-expanded={open} data-testid="infotip" onClick={() => setOpen(true)} onFocus={() => setOpen(true)}
        onBlur={() => setOpen(false)} onKeyDown={(e) => { if (e.key === "Escape") setOpen(false); }}>
        i
      </button>
      <span role="tooltip" id={id} className="infotip-text" hidden={!open}>{text}</span>
    </span>
  );
}

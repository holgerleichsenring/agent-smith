"use client";

import { InfoTip } from "@/components/config/InfoTip";
import { useT } from "@/hooks/useT";

// 2026-12-01-b518d: a PoC's title — free text, what people call it; two PoCs may share one.

export function TitleField({ id, value, onChange, testId }: { id: string; value: string; onChange: (title: string) => void; testId: string }) {
  const t = useT();
  return (
    <div className="poc-field">
      <label htmlFor={id}>
        {t("pocs.naming.title.label")} <InfoTip text={t("pocs.naming.title.info")} label={t("pocs.naming.title.label")} />
      </label>
      <input id={id} type="text" value={value} autoComplete="off" onChange={(e) => onChange(e.target.value)} data-testid={testId} />
    </div>
  );
}

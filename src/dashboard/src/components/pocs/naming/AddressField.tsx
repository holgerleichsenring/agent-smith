"use client";

import { InfoTip } from "@/components/config/InfoTip";
import { useT } from "@/hooks/useT";
import type { PocAddressCheck } from "@/lib/pocsApi";

// 2026-12-01-b518d: a PoC's address — the subdomain it is reached at — with whether it is free, as the server said.

export function AddressField({ id, value, onChange, check, testId }: {
  id: string; value: string; onChange: (address: string) => void; check: PocAddressCheck | null; testId: string;
}) {
  const t = useT();
  return (
    <div className="poc-field">
      <label htmlFor={id}>
        {t("pocs.naming.address.label")} <InfoTip text={t("pocs.naming.address.info")} label={t("pocs.naming.address.label")} />
      </label>
      <input id={id} type="text" className="mono" value={value} spellCheck={false} autoComplete="off"
        onChange={(e) => onChange(e.target.value)} data-testid={testId} />
      {check && !check.available
        ? <span className="poc-meta poc-bad" role="alert" data-testid={`${testId}-taken`}>{check.reason}</span>
        : <span className="poc-meta" data-testid={`${testId}-host`}>
          {check?.available && check.host ? t("pocs.naming.address.free", { host: check.host }) : t("pocs.naming.address.help")}
        </span>}
    </div>
  );
}

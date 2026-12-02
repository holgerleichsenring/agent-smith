"use client";

import { useSearchParams } from "next/navigation";
import { useLacksPermission } from "@/hooks/useLacksPermission";
import { usePocsFeature, type PocsStatus } from "@/hooks/usePocsFeature";
import { useT } from "@/hooks/useT";
import type { T } from "@/lib/i18n/translate";
import { PocList } from "./PocList";
import "@/styles/pocs.css";

// 2026-11-23-933da: /pocs — the list when the feature is on and readable, else one plain sentence saying why not.
// 'Target settings' shows unless the caller is known to lack config.read.
// 2026-12-02-7754: ?deleted=<title> — the PoC page sent the reader here after Delete PoC; the list says so.

export const CONFIG_READ = "config.read";

/** Why the PoCs area shows no list: off, not permitted, failed, or still loading. The import page says it the same way. */
export function pocsUnavailable(t: T, status: PocsStatus, failed: boolean): string {
  return status === "off" ? t("pocs.off")
    : status === "forbidden" ? t("pocs.forbidden")
    : failed ? t("pocs.failed") : t("pocs.loading");
}

export function PocsHome() {
  const t = useT();
  const { status, list, failed } = usePocsFeature();
  const lacksConfig = useLacksPermission(CONFIG_READ);
  const deleted = useSearchParams()?.get("deleted") ?? null;
  if (status === "on" && list) return <PocList list={list} showSettings={!lacksConfig} deleted={deleted} />;
  const sentence = pocsUnavailable(t, status, failed);
  return (
    <>
      <div className="m-head"><div><h1>{t("pocs.title")}</h1></div></div>
      <div className="msub note" data-testid={`pocs-${failed ? "failed" : status}`}>{sentence}</div>
    </>
  );
}

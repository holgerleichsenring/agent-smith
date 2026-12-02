"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import { POC_TABS, pocTabPath, type PocTab } from "@/lib/pocRevisionPath";

// 2026-12-02-765fd: the PoC page's tabs — links with their own addresses; the current one carries aria-current, as the
// ticket page's section bar does. On a phone the bar scrolls sideways.

const LABEL: Record<PocTab, TextKey> = {
  running: "pocs.tabs.running", history: "pocs.tabs.history", settings: "pocs.tabs.settings", people: "pocs.tabs.people",
};

export function PocTabBar({ pocId, tab }: { pocId: number; tab: PocTab }) {
  const t = useT();
  return (
    <nav className="poc-tabs" aria-label={t("pocs.tabs.label")} data-testid="poc-tabs">
      {POC_TABS.map((each) => (
        <Link key={each} href={pocTabPath(pocId, each)} className={each === tab ? "on" : undefined}
          aria-current={each === tab ? "page" : undefined} data-testid={`poc-tab-${each}`}>
          {t(LABEL[each])}
        </Link>
      ))}
    </nav>
  );
}

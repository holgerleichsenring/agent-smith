// 2026-11-23-933dc: the dashboard's address of one PoC revision — the page that shows its scan verdict.

export function pocRevisionPagePath(pocId: number, revision: number): string {
  return `/pocs/${encodeURIComponent(String(pocId))}/revisions/${encodeURIComponent(String(revision))}`;
}

/** 2026-11-23-c81ec: the dashboard's address of one PoC rollout — the steps of the run that deployed it. */
export function pocRolloutPagePath(pocId: number, runId: string): string {
  return `/pocs/${encodeURIComponent(String(pocId))}/rollouts/${encodeURIComponent(runId)}`;
}

/** 2026-11-23-c81ed: the dashboard's address of one PoC — its detail page with the lifecycle acts. */
export function pocDetailPagePath(pocId: number): string {
  return `/pocs/${encodeURIComponent(String(pocId))}`;
}

/** 2026-12-02-765fd: the tabs of a PoC's page, each with its own address. */
export type PocTab = "running" | "history" | "settings" | "people";

export const POC_TABS: readonly PocTab[] = ["running", "history", "settings", "people"];

/** 2026-12-02-765fd: the address of one tab of a PoC's page; Running is the PoC's own address. */
export function pocTabPath(pocId: number, tab: PocTab): string {
  return tab === "running" ? pocDetailPagePath(pocId) : `${pocDetailPagePath(pocId)}/${tab}`;
}

/** 2026-12-02-765fd: the tab an address of a PoC's page names; any other address is Running. */
export function pocTabOf(pathname: string | null | undefined): PocTab {
  const last = (pathname ?? "").replace(/\/+$/, "").split("/").pop();
  return POC_TABS.includes(last as PocTab) ? (last as PocTab) : "running";
}

/** 2026-12-01-7adea: the import page bound to one PoC — the ZIP becomes its next revision. */
export function pocNewVersionPath(pocId: number): string {
  return `/pocs/import?poc=${encodeURIComponent(String(pocId))}`;
}

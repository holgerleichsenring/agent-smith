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

/** 2026-12-02-29a3a: the sections of a PoC's page in the order its section nav lists them, each with its own address
 *  (765fd's four tabs before). */
export type PocSection = "overview" | "deployments" | "general" | "variables" | "readiness" | "people" | "danger";

export const POC_SECTIONS: readonly PocSection[] = ["overview", "deployments", "general", "variables", "readiness", "people", "danger"];

/** 2026-12-02-29a3a: the address of one section of a PoC's page; Overview is the PoC's own address. */
export function pocSectionPath(pocId: number, section: PocSection): string {
  return section === "overview" ? pocDetailPagePath(pocId) : `${pocDetailPagePath(pocId)}/${section}`;
}

/** 2026-12-02-29a3a: the section an address of a PoC's page names; any other address is Overview. */
export function pocSectionOf(pathname: string | null | undefined): PocSection {
  const last = (pathname ?? "").replace(/\/+$/, "").split("/").pop();
  return last !== "overview" && POC_SECTIONS.includes(last as PocSection) ? (last as PocSection) : "overview";
}

/** 2026-12-01-7adea: the import page bound to one PoC — the ZIP becomes its next revision. */
export function pocNewVersionPath(pocId: number): string {
  return `/pocs/import?poc=${encodeURIComponent(String(pocId))}`;
}

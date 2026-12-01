import type { CallerIdentity } from "@/lib/identityApi";

// 2026-11-23-933da: a PoC-only caller — one whose only work here is their PoCs. They hold pocs.read globally, no
// global runs.read, and every project that grants them runs.read is a poc- project (the per-person project the
// server binds them to). The sidebar shows such a caller only PoCs, and / sends them to /pocs.
// 2026-12-01-7cfbb: tightened — their global permissions are within pocs.read, pocs.write and identity.read, and only
// poc- projects grant them anything, because the shell now sends such a caller away from every other route: a custom
// role with pocs.read beside config or dialog permissions is not PoC-only.

export const POCS_READ = "pocs.read";
export const RUNS_READ = "runs.read";
export const POC_PROJECT_PREFIX = "poc-";

/** Where a PoC-only caller's shell lives. */
export const POCS_HOME = "/pocs";

const POC_ONLY_GLOBAL = new Set([POCS_READ, "pocs.write", "identity.read"]);

export function isPocOnly(identity: CallerIdentity | null): boolean {
  if (!identity || !identity.permissions.includes(POCS_READ)) return false;
  if (identity.permissions.some((permission) => !POC_ONLY_GLOBAL.has(permission))) return false;
  return Object.entries(identity.projectPermissions ?? {})
    .filter(([, granted]) => granted.length > 0)
    .every(([project]) => project.toLowerCase().startsWith(POC_PROJECT_PREFIX));
}

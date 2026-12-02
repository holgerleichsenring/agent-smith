import type { PocClusterAct } from "@/lib/pocsApi";

// 2026-12-02-8d8d: the acts whose run the cluster card follows live. 2026-12-02-765fb: a deployment's delete too; only
// Delete PoC (remove) is not followed there — once its run ends, nothing of the PoC is left to read.

export const POC_CLUSTER_ACTS: readonly PocClusterAct[] = ["stop", "start", "rollback", "apply", "delete"];

export function isClusterAct(act: string): act is PocClusterAct {
  return (POC_CLUSTER_ACTS as readonly string[]).includes(act);
}

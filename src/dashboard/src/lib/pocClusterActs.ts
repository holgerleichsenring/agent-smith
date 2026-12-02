import type { PocClusterAct } from "@/lib/pocsApi";

// 2026-12-02-8d8d: the acts whose run the cluster card follows live. 2026-12-02-765fb: a deployment's delete too.
// 2026-12-02-7754: and Delete PoC (remove) — followed until its run ends; once it deleted the PoC the page goes to the list.

export const POC_CLUSTER_ACTS: readonly PocClusterAct[] = ["stop", "start", "rollback", "apply", "delete", "remove"];

export function isClusterAct(act: string): act is PocClusterAct {
  return (POC_CLUSTER_ACTS as readonly string[]).includes(act);
}

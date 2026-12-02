import type { PocClusterAct } from "@/lib/pocsApi";

// 2026-12-02-8d8d: the acts whose run the cluster card follows live — every act but delete, which keeps its danger zone.

export const POC_CLUSTER_ACTS: readonly PocClusterAct[] = ["stop", "start", "rollback", "apply"];

export function isClusterAct(act: string): act is PocClusterAct {
  return (POC_CLUSTER_ACTS as readonly string[]).includes(act);
}

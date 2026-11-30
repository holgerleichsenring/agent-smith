import type { StudioEntity } from "@/lib/configApi";

// 2026-11-30-4b84c: which host a PoC target's source repo lives on, so the build section shows only that host's names.
// A connection/name value takes its connection's type (azure_devops, github, gitlab — spelled with or without a
// separator); a catalog repo name carries no host the form can read, and an unknown connection or type gives null.

export type PocSourceHost = "azuredevops" | "github" | "gitlab";

const HOSTS: Record<string, PocSourceHost> = { azuredevops: "azuredevops", github: "github", gitlab: "gitlab" };

export function pocSourceHost(sourceRepo: string, connections: StudioEntity[], repos: StudioEntity[]): PocSourceHost | null {
  const value = sourceRepo.trim();
  const slash = value.indexOf("/");
  if (slash < 0 || repos.some((r) => r.id === value)) return null;
  const connection = connections.find((c) => c.id === value.slice(0, slash));
  const type = connection && "type" in connection && typeof connection.type === "string" ? connection.type : "";
  return HOSTS[type.toLowerCase().replace(/[^a-z]/g, "")] ?? null;
}

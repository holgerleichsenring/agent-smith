"use client";

import { useFindings } from "@/lib/useFindings";
import { useT } from "@/hooks/useT";
import { useShellScope } from "@/hooks/useShellScope";

/**
 * p0391a: names what is down and why, above every route. The server no longer refuses to
 * start on a broken dependency or a broken trigger, so "it came up" stopped meaning "it is
 * fine" — without this the degraded state is only visible in container logs.
 */
export function DegradedBanner() {
  // 2026-12-01-82f2: a PoC-only or not-yet-admitted caller has no use for, and no way to act on, the server's health.
  const scope = useShellScope();
  // 2026-12-02-b4ac: only a full-scope caller listens on the hub, so a cleared finding disappears straight away.
  const findings = useFindings(scope === "full");
  const t = useT();
  if (scope !== "full" || findings === null || !findings.degraded) return null;

  const blocking = findings.findings.filter((f) => f.severity === "blocking");
  return (
    <aside
      role="alert"
      data-testid="degraded-banner"
      className="border-b border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900"
    >
      <p className="font-medium">
        {t("shell.degraded.title", { count: blocking.length })}
      </p>
      <ul className="mt-2 space-y-1">
        {blocking.map((f, i) => (
          <li key={`${f.subsystem}-${f.project ?? ""}-${f.trigger ?? ""}-${i}`}>
            <span className="font-mono text-xs">{unitOf(f.subsystem, f.project, f.trigger)}</span>{" "}
            {f.reason}
          </li>
        ))}
      </ul>
    </aside>
  );
}

function unitOf(subsystem: string, project: string | null, trigger: string | null): string {
  return [subsystem, project, trigger].filter(Boolean).join(" / ");
}

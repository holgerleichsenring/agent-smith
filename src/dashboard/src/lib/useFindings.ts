"use client";

import { useEffect, useMemo, useState } from "react";
import { fetchFindings, type StartupFindings } from "@/lib/findingsApi";
import { getJobsHubClient, type JobsHubClient } from "@/lib/JobsHubClient";
import { HUB_URL } from "@/hooks/useJobsHub";
import { isSilentReturnFrame } from "@/lib/auth/silentReturnFrame";
import { connectedListener } from "@/lib/tickets/connectedAgain";

export const FINDINGS_POLL_INTERVAL_MS = 30_000;

/**
 * p0391a: the server's own account of itself, refreshed while the operator watches.
 *
 * 2026-08-25-8c97: extracted from the degraded banner, because the build difference is a
 * second reading of the same document — a finding the same poll already carries, shown
 * with a different action. A findings endpoint that cannot be reached says nothing: this
 * answers null, and every caller renders nothing rather than guessing.
 *
 * 2026-12-02-b4ac: live, it follows the server. A FindingsChanged nudge reads again at once, and
 * so does a hub that connects again after a drop, which is what a restarted server looks like.
 * The timed read stays: findings live per server and the hub reaches one server's clients, and a
 * caller outside the overview audience hears no nudge at all.
 */
export function useFindings(live = false, client?: JobsHubClient): StartupFindings | null {
  const [findings, setFindings] = useState<StartupFindings | null>(null);
  const hub = useMemo(() => (live ? client ?? getJobsHubClient(HUB_URL) : null), [live, client]);

  useEffect(() => {
    let cancelled = false;
    let inFlight: AbortController | null = null;
    const load = async () => {
      inFlight?.abort();
      const controller = new AbortController();
      inFlight = controller;
      try {
        const next = await fetchFindings(controller.signal);
        if (!cancelled) setFindings(next);
      } catch {
        if (!cancelled && !controller.signal.aborted) setFindings(null);
      }
    };
    void load();
    const timer = setInterval(() => void load(), FINDINGS_POLL_INTERVAL_MS);
    const stopFollowing = hub && !isSilentReturnFrame() ? follow(hub, () => void load(), () => cancelled) : null;
    return () => {
      cancelled = true;
      inFlight?.abort();
      clearInterval(timer);
      stopFollowing?.();
    };
  }, [hub]);

  return findings;
}

function follow(hub: JobsHubClient, read: () => void, gone: () => boolean): () => void {
  const offChanged = hub.findingsChanged.add(read);
  const offConnected = hub.connectionState.add(connectedListener(hub.state(), { first: () => {}, again: read }));
  let leave: (() => Promise<void>) | null = null;
  hub.subscribeOverview()
    .then((cancel) => (gone() ? void cancel() : (leave = cancel)))
    .catch(() => { /* the timed read still runs */ });
  return () => {
    offChanged();
    offConnected();
    void leave?.();
  };
}

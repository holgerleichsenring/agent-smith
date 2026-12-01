"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { usePathname } from "next/navigation";
import { getJobsHubClient, type JobsHubClient } from "@/lib/JobsHubClient";
import { HUB_URL } from "@/hooks/useJobsHub";
import { isSilentReturnFrame } from "@/lib/auth/silentReturnFrame";
import { refusalIn, type ApiRefusal } from "@/lib/apiResponse";
import { useShellScope } from "@/hooks/useShellScope";
import { fetchTickets } from "@/lib/ticketsApi";
import { TICKETS_PATH } from "@/lib/TicketBucketFilter";
import type { TicketListView } from "@/types/tickets";
import { CoalescedRefetch } from "./CoalescedRefetch";
import { connectedListener } from "./connectedAgain";

// 2026-10-13-9a59p: the ONE read of the ticket list that the rail and the list share — the
// unfiltered first page and the counts. The list is computed from up to 5000 runs per request with
// no cache, and RunsChanged fires on every step and LLM call, so reads coalesce by route: a ticket
// nudge within 2 s, RunsChanged within 2 s while a ticket route is shown and within 15 s elsewhere
// (only the rail's counts read it there). Configuration routes show no ticket and fetch nothing.
// 2026-11-23-1e76a: a ticket page is "elsewhere" — only the rail's counts and the top bar read the list there, and its
// own store follows the ticket. A Connected reads the list at once only after a drop; the first one schedules it like a
// RunsChanged, for a nudge sent before the overview group was joined.
// 2026-12-01-7cfbb: read only for a caller the whole shell is for — not for a PoC-only caller, one holding nothing yet,
// or before that is known.

export const TICKET_NUDGE_MS = 2000;
export const RUNS_NUDGE_ON_TICKETS_MS = 2000;
export const RUNS_NUDGE_ELSEWHERE_MS = 15000;

export interface TicketListState {
  list: TicketListView | null;
  refusal: ApiRefusal | null;
  failed: boolean;
  /** Bumped by every read that landed — a bucket view refetches its own page on it. */
  version: number;
  /** 2026-10-15-114fd: read again now — after a person's act on a row changed its bucket. */
  reread: () => void;
}

const EMPTY: TicketListState = { list: null, refusal: null, failed: false, version: 0, reread: () => {} };
const Ctx = createContext<TicketListState>(EMPTY);

export function TicketListProvider({ children, client }: { children: ReactNode; client?: JobsHubClient }) {
  const pathname = usePathname() ?? "/";
  const configMode = pathname.startsWith("/config");
  const full = useShellScope() === "full";
  const onTickets = pathname === TICKETS_PATH;
  const hub = useMemo(() => client ?? getJobsHubClient(HUB_URL), [client]);
  const [state, setState] = useState<Omit<TicketListState, "reread">>(EMPTY);
  const onTicketsRef = useRef(onTickets);
  const refetchRef = useRef<CoalescedRefetch | null>(null);
  onTicketsRef.current = onTickets;

  useEffect(() => {
    if (configMode || !full || isSilentReturnFrame()) return;
    let cancelled = false;
    let inFlight: AbortController | null = null;
    const fetchNow = () => {
      inFlight?.abort();
      const ctrl = new AbortController();
      inFlight = ctrl;
      fetchTickets({}, ctrl.signal)
        .then((list) => {
          if (!cancelled) setState((s) => ({ list, refusal: null, failed: false, version: s.version + 1 }));
        })
        .catch((thrown: unknown) => {
          if (cancelled || ctrl.signal.aborted) return;
          const refusal = refusalIn(thrown);
          setState((s) => ({ ...s, refusal, failed: refusal === null }));
        });
    };
    const refetch = new CoalescedRefetch(fetchNow);
    refetchRef.current = refetch;
    const offTicket = hub.ticketActivityChanged.add(() => refetch.within(TICKET_NUDGE_MS));
    const runsWindow = () => (onTicketsRef.current ? RUNS_NUDGE_ON_TICKETS_MS : RUNS_NUDGE_ELSEWHERE_MS);
    const offRuns = hub.runsChanged.add(() => refetch.within(runsWindow()));
    const offConn = hub.connectionState.add(connectedListener(hub.state(), {
      first: () => refetch.within(runsWindow()),
      again: () => refetch.within(0), // replaces a held read rather than adding one
    }));
    let leave: (() => Promise<void>) | null = null;
    hub.subscribeOverview()
      .then((cancel) => (cancelled ? void cancel() : (leave = cancel)))
      .catch(() => { /* the connection state surfaces it */ });
    fetchNow();
    return () => {
      cancelled = true;
      refetch.cancel();
      refetchRef.current = null;
      inFlight?.abort();
      offTicket();
      offRuns();
      offConn();
      leave?.();
    };
  }, [hub, configMode, full]);

  // Arriving on the ticket list from elsewhere (a ticket page included): a read held for the 15 s window is due now.
  const wasOnTickets = useRef(onTickets);
  useEffect(() => {
    if (onTickets && !wasOnTickets.current) refetchRef.current?.within(0);
    wasOnTickets.current = onTickets;
  }, [onTickets]);

  const reread = useCallback(() => refetchRef.current?.within(0), []);
  const value = useMemo(() => ({ ...state, reread }), [state, reread]);
  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}

/** The shared ticket list; without a provider, nothing has been read. */
export function useTicketList(): TicketListState {
  return useContext(Ctx);
}

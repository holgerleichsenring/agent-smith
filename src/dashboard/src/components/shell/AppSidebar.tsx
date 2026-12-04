"use client";

import { useEffect, useMemo, useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  CalendarDays, ChartColumn, CirclePlay, Clock, GitFork, GitPullRequest, Inbox, LayoutGrid, MessagesSquare, PanelLeft, Plus, Rocket, Ticket, Terminal,
} from "lucide-react";
import { useJobsHub } from "@/hooks/useJobsHub";
import { useOpenPrCount } from "@/hooks/useOpenPrCount";
import { useSeriesRunCount } from "@/hooks/useSeriesRunCount";
import { useT } from "@/hooks/useT";
import { useRecentPlaces } from "@/hooks/useRecentPlaces";
import { useSidebarCollapsed } from "@/hooks/useSidebarCollapsed";
import { bucketRuns } from "@/components/jobs/mission/missionBuckets";
import { totalTickets } from "@/components/tickets/ticketSections";
import { mergeNewestFirst } from "@/lib/runs/mergeNewestFirst";
import { splitSystemRuns } from "@/lib/runs/systemRuns";
import { useShowSystemRuns } from "@/hooks/useShowSystemRuns";
import { bucketHref, RUNS_PATH, useRunBucketFilter } from "@/lib/RunBucketFilter";
import { TICKETS_PATH, ticketBucketHref, useTicketBucketFilter, type TicketBucketFilter } from "@/lib/TicketBucketFilter";
import { useTicketList } from "@/lib/tickets/TicketListProvider";
import { hasSectionBar } from "@/lib/sectionBarPage";
import { SERIES_PATH } from "@/lib/seriesRunAddress";
import { cn } from "@/lib/utils";
import { yourMoveCount } from "@/components/tickets/holds/holdWords";
import { useHoldsAdmin } from "@/hooks/useHoldsAdmin";
import { useKnownIdentity } from "@/hooks/useKnownIdentity";
import { usePocsFeature } from "@/hooks/usePocsFeature";
import { POCS_HOME } from "@/lib/pocAccess";
import { useShellScope } from "@/hooks/useShellScope";
import { sidebarItems, type SidebarItemId } from "./sidebarItems";
import { ProfileMenu } from "./ProfileMenu";
import { useInstallationTheme } from "./InstallationThemeProvider";
import { themeLogoUrl, type ThemeAnswer } from "@/lib/installationTheme";
import { SidebarGroup, SidebarItem } from "./SidebarItem";

// 2026-11-16-0440c: the approved flat sidebar. New work on top, then the work itself (Your move,
// Tickets, Runs, Pull requests), the Insight pages and the pages this browser opened last. A
// list's states are pills on the list, not items here; settings sit behind the profile at the
// foot. Selection is read from the URL, so a reload or a deep link marks the same item.
//
// Your move is the tickets' Needs you bucket: nothing else on the server says what waits on a
// person across tickets and runs. Its count is that bucket's, so the item and the page it opens
// cannot disagree.
//
// There is no Projects group: no list page filters by project, so a project item would have
// nowhere true to go.

const isModified = (event: React.MouseEvent) => event.metaKey || event.ctrlKey || event.shiftKey || event.altKey;

export function AppSidebar() {
  const pathname = usePathname() ?? "/";
  const [chosen, toggle] = useSidebarCollapsed();
  // 2026-11-17-8d1ca: a ticket page has its own section bar beside this one, so the sidebar shows icons only there.
  // 2026-11-17-d762a: and so does Work it out, whose conversations are its bar.
  const ownBar = hasSectionBar(pathname);
  const collapsed = chosen || ownBar;
  // 2026-12-01-7cfbb: the counts and the runs overview are read only for a caller the whole shell is for.
  const scope = useShellScope();
  const full = scope === "full";
  const tickets = useTicketList().list?.counts;
  const yourMoves = yourMoveCount(tickets, useHoldsAdmin()); // 2026-11-23-31dcg: an admin's Your move adds the admin holds
  const ticketFilter = useTicketBucketFilter();
  const runFilter = useRunBucketFilter();
  const { overview } = useJobsHub(full);
  const openPrs = useOpenPrCount(full);
  const runningSeries = useSeriesRunCount(pathname, full); // 2026-11-23-31dcc
  const t = useT();
  const theme = useInstallationTheme(); // 2026-12-03-2ab4c
  const recent = useRecentPlaces(pathname);
  // 2026-11-23-933da: what this caller sees — sidebarItems decides, from the known identity and GET /api/pocs.
  // 2026-12-01-7cfba: and the shell scope: nothing while it is unknown or the caller holds nothing yet.
  const visible = new Set<SidebarItemId>(sidebarItems(useKnownIdentity(), usePocsFeature().status, scope));
  const show = (item: SidebarItemId) => visible.has(item);

  // The same merge, system-run toggle (2026-11-24-35ff) and bucketing the runs list renders, so the count matches it.
  const [showSystem] = useShowSystemRuns();
  const inFlight = useMemo(() => {
    if (!overview) return undefined;
    const shown = splitSystemRuns(mergeNewestFirst(overview.active, overview.recent), showSystem).shown;
    const buckets = bucketRuns(shown);
    return buckets.needsYou.length + buckets.running.length + buckets.queued.length;
  }, [overview, showSystem]);

  const onTickets = pathname === TICKETS_PATH;
  const yourMoveActive = onTickets && ticketFilter.filter === "needs-you";
  const under = (href: string) => pathname === href || pathname.startsWith(`${href}/`);

  const chooseTickets = (bucket: TicketBucketFilter) => (event: React.MouseEvent) => {
    if (isModified(event)) return;
    event.preventDefault();
    ticketFilter.select(bucket);
  };
  const chooseRuns = (event: React.MouseEvent) => {
    if (isModified(event)) return;
    event.preventDefault();
    runFilter.select("all");
  };

  return (
    <nav
      aria-label={t("shell.nav.main")}
      data-testid="app-sidebar"
      data-collapsed={collapsed ? "true" : "false"}
      className={cn("app-sidebar", collapsed && "collapsed", theme?.sidebar === "brand" && "brand")}
    >
      <div className="sb-brand">
        {/* 2026-11-18-73ca: the brand is the way back to home. 2026-11-30-a950: the codeably.ai wordmark; collapsed (or on a
            narrow screen) the icon. */}
        <Link href={scope === "pocs" ? POCS_HOME : "/"} className={cn("sb-brand-link", !theme && "codeably")} aria-label={t("shell.nav.home")} data-testid="sidebar-home">
          {theme ? <ThemeBrand theme={theme} collapsed={collapsed} /> : <>
            <Terminal size={20} strokeWidth={2} aria-hidden="true" className="sb-brand-icon" />
            {!collapsed && (
              <span className="sb-brand-name" data-testid="sidebar-wordmark">
                <span className="wm-code">code</span><span className="wm-ably">ably</span><span className="wm-ai">.ai</span>
              </span>
            )}
          </>}
        </Link>
        {!ownBar && <button
          type="button"
          className="sb-toggle"
          onClick={toggle}
          aria-label={collapsed ? t("shell.nav.expand") : t("shell.nav.collapse")}
          title={collapsed ? t("shell.nav.expand") : t("shell.nav.collapse")}
          data-testid="sidebar-toggle"
        >
          <PanelLeft size={16} strokeWidth={1.8} aria-hidden="true" />
        </button>}
      </div>

      {/* 2026-11-18-73ca: + starts new work on home's composer; the conversations are Work it out, below. */}
      {show("new-work") && <Link
        href="/"
        className={cn("sb-new", pathname === "/" && "on")}
        title={t("shell.nav.newWork")}
        aria-label={collapsed ? t("shell.nav.newWork") : undefined}
        aria-current={pathname === "/" ? "page" : undefined}
        data-testid="sidebar-new-work"
      >
        <Plus size={16} strokeWidth={2.2} aria-hidden="true" />
        {!collapsed && <span>{t("shell.nav.newWork")}</span>}
      </Link>}

      {show("work-it-out") && <SidebarItem
        label={t("shell.nav.workItOut")}
        href="/spec-dialog"
        icon={MessagesSquare}
        active={under("/spec-dialog")}
        collapsed={collapsed}
        testId="sidebar-work-it-out"
      />}
      {/* 2026-11-23-31dcc: every series a conversation filed, directly below the conversations that file them. */}
      {show("series") && <SidebarItem
        label={t("series.nav")}
        href={SERIES_PATH}
        icon={GitFork}
        active={under(SERIES_PATH)}
        collapsed={collapsed}
        count={runningSeries ?? undefined}
        testId="sidebar-series"
      />}

      {show("your-move") && <SidebarItem
        label={t("shell.nav.yourMove")}
        href={ticketBucketHref("needs-you")}
        icon={Inbox}
        active={yourMoveActive}
        collapsed={collapsed}
        count={yourMoves}
        attention
        onClick={chooseTickets("needs-you")}
        testId="sidebar-your-move"
      />}
      {show("tickets") && <SidebarItem
        label={t("shell.nav.tickets")}
        href={TICKETS_PATH}
        icon={Ticket}
        active={under(TICKETS_PATH) && !yourMoveActive}
        collapsed={collapsed}
        count={tickets ? totalTickets(tickets) : undefined}
        onClick={chooseTickets("all")}
        testId="sidebar-tickets"
      />}
      {show("runs") && <SidebarItem
        label={t("shell.nav.runs")}
        href={bucketHref("all")}
        icon={CirclePlay}
        active={under(RUNS_PATH) || under("/jobs")}
        collapsed={collapsed}
        count={inFlight}
        onClick={chooseRuns}
        testId="sidebar-runs"
      />}
      {show("pull-requests") && <SidebarItem
        label={t("shell.nav.pullRequests")}
        href="/pull-requests"
        icon={GitPullRequest}
        active={under("/pull-requests")}
        collapsed={collapsed}
        count={openPrs ?? undefined}
        testId="sidebar-pull-requests"
      />}
      {/* 2026-11-23-8df6a: what merged and what codeably deployed, right below Pull requests (PoCs follow it). */}
      {show("deployments") && <SidebarItem
        label={t("deployments.nav")}
        href="/deployments"
        icon={Rocket}
        active={under("/deployments")}
        collapsed={collapsed}
        testId="sidebar-deployments"
      />}

      {/* 2026-11-23-933da: Pull requests, Deployments (2026-11-23-8df6a), then PoCs. */}
      {show("pocs") && <SidebarItem label={t("pocs.nav")} href="/pocs" icon={LayoutGrid} active={under("/pocs")} collapsed={collapsed} testId="sidebar-pocs" />}

      {show("insight") && <SidebarGroup label={t("shell.nav.insight")} collapsed={collapsed} />}
      {show("overview") && <SidebarItem label={t("shell.nav.overview")} href="/overview" icon={ChartColumn} active={under("/overview")} collapsed={collapsed} testId="sidebar-overview" />}
      {show("delivery") && <SidebarItem label={t("shell.nav.delivery")} href="/delivery" icon={CalendarDays} active={under("/delivery")} collapsed={collapsed} testId="sidebar-delivery" />}

      {show("recent") && recent.length > 0 && <SidebarGroup label={t("shell.nav.recent")} collapsed={collapsed} />}
      {show("recent") && recent.map((place) => (
        <SidebarItem
          key={place.href}
          label={place.label}
          href={place.href}
          icon={Clock}
          active={pathname === place.href}
          collapsed={collapsed}
          testId={`sidebar-recent-${place.href}`}
        />
      ))}

      <ProfileMenu collapsed={collapsed} />
      {theme && <PoweredBy collapsed={collapsed} />}
    </nav>
  );
}

// 2026-12-03-2ab4c: an installation's theme names the product in the brand row — its logo (else the name's initial),
// its name and subtitle; collapsed or narrow, the logo alone.
/** 2026-12-04-ffcb: a logo at least this many times as wide as high is a wordmark — it carries the name itself. */
export const WIDE_LOGO_RATIO = 2;

/** The logo's width/height once it has loaded, or null while it has not (or there is none). */
export function useLogoRatio(src: string | null): number | null {
  const [ratio, setRatio] = useState<{ src: string; value: number } | null>(null);
  useEffect(() => {
    if (!src) return;
    let live = true;
    const image = new Image();
    image.onload = () => {
      if (live && image.naturalWidth > 0 && image.naturalHeight > 0) setRatio({ src, value: image.naturalWidth / image.naturalHeight });
    };
    image.src = src;
    return () => { live = false; };
  }, [src]);
  return ratio && ratio.src === src ? ratio.value : null;
}

function ThemeBrand({ theme, collapsed }: { theme: ThemeAnswer; collapsed: boolean }) {
  const name = theme.productName ?? "";
  const logo = themeLogoUrl(theme);
  const ratio = useLogoRatio(logo);
  const initial = name.slice(0, 1).toUpperCase();
  // 2026-12-04-ffcb: a wordmark fills the brand row and the name does not repeat beside it; collapsed (or narrow,
  // by CSS) the name's initial stands in — a wordmark squeezed into the tile would be unreadable.
  if (logo && ratio !== null && ratio >= WIDE_LOGO_RATIO) {
    return (
      <>
        <span className="sb-logo sb-logo-initial" data-testid="sidebar-theme-logo" aria-hidden="true">
          {initial}
        </span>
        {!collapsed && (
          <span className="sb-logo-wide" data-testid="sidebar-theme-logo-wide"><img src={logo} alt={name} /></span>
        )}
      </>
    );
  }
  return (
    <>
      <span className={logo ? "sb-logo has-image" : "sb-logo"} data-testid="sidebar-theme-logo" aria-hidden="true">
        {logo ? <img src={logo} alt="" /> : initial}
      </span>
      {!collapsed && (
        <span className="sb-pname" data-testid="sidebar-theme-name">
          {name}
          {theme.subtitle && <small data-testid="sidebar-theme-subtitle">{theme.subtitle}</small>}
        </span>
      )}
    </>
  );
}

const CODEABLY_URL = "https://codeably.ai";

// 2026-12-03-2ab4c: whenever a theme is active the foot says what it runs on, linking to codeably.ai; no setting hides
// it. Collapsed (or narrow) a small codeably mark carries the same link.
function PoweredBy({ collapsed }: { collapsed: boolean }) {
  const t = useT();
  return (
    <div className={cn("sb-powered", collapsed && "collapsed")} data-testid="sidebar-powered-by">
      {!collapsed && (
        <span className="sb-powered-text">
          {t("shell.poweredBy")} <a href={CODEABLY_URL} target="_blank" rel="noopener noreferrer" data-testid="sidebar-powered-by-link">codeably.ai</a>
        </span>
      )}
      <a
        href={CODEABLY_URL}
        target="_blank"
        rel="noopener noreferrer"
        className="sb-powered-mark"
        aria-label={t("shell.poweredByLabel")}
        title={t("shell.poweredByLabel")}
        data-testid="sidebar-powered-by-mark"
      >
        <Terminal size={14} strokeWidth={2} aria-hidden="true" />
      </a>
    </div>
  );
}

import { ENTITY_KINDS, ENTITY_LABEL, ENTITY_LABEL_KEY } from "@/components/config/entities";
import {
  SETTING_GROUPS,
  SETTING_KEYS,
  SETTING_LABEL,
  SETTING_LABEL_KEY,
  SETTINGS_NAV,
  settingsNavLabel,
  settingsNavName,
} from "@/components/config/settings";
import type { TextKey } from "@/lib/i18n/translate";

// 2026-08-27-1ed6: the header says WHERE YOU ARE, and this is the one table it reads.
// A second list of names beside the rail's would drift on the first rename, so the rail
// links and the header labels are asserted against each other by a test rather than kept
// in step by hand.
//
// The table maps a PATH to a place, not a rail entry to a place: the runs list's bucket views
// share "/runs" and differ only by a ?bucket= query, which the root layout may not read (a
// search-param hook there fails the build for every statically rendered route). So "/runs" is
// ONE place — "Runs" — and a query string is dropped before the lookup.
//
// The catalog and settings places are DERIVED from the same constants the config rail and
// the studio render, so a renamed entity kind or settings key renames its place too.

const RUN_PLACE = "Run";
const RUN_WHY_PLACE = "Run · why";
const TICKET_PLACE = "Ticket";

const FIXED_PLACES: Record<string, string> = {
  // 2026-11-17-d6fba: / is the input page; the runs list moved to /runs.
  "/": "Home",
  "/runs": "Runs",
  // 2026-10-13-9a59p: the ticket list; its six bucket views are ?bucket= queries of one place.
  "/tickets": "Tickets",
  "/pull-requests": "Pull requests",
  // 2026-11-23-8df6a: merged pull requests and codeably's deploys, below Pull requests.
  "/deployments": "Deployments",
  // 2026-11-23-933da: the PoCs list, shown when the feature is on and the caller may read it.
  "/pocs": "PoCs",
  // 2026-11-23-933db: importing a PoC ZIP.
  "/pocs/import": "Import a PoC",
  // 2026-11-23-31dcc: every series a conversation filed (the search names it in the chosen language through PLACE_KEYS).
  "/series": "Series",
  // 2026-09-15-cb3e: where the work is DESIGNED — a peer of the two above, not a
  // diagnostic under /system.
  "/spec-dialog": "Work it out",
  // 2026-09-21-f237b: the surface's second view — every conversation the caller holds.
  "/spec-dialog/conversations": "Conversations",
  // 2026-08-27-7463: the one Insight destination — spend, runs by outcome and
  // criteria outcomes, where /system/cost, /system/today and /system/expectations
  // used to be three pages.
  "/overview": "Overview",
  // 2026-10-25-0099c: the tickets of a day, week or month, beside the Overview.
  "/delivery": "Delivery",
  "/identity": "Your identity",
  "/system": "System",
  "/system/tracker": "Tracker",
  "/system/webhooks": "Webhooks",
  "/system/chat": "Chat dispatchers",
  "/system/config": "Config file reads",
  "/system/catalog": "Skill catalog & vocabulary",
  "/system/attention": "Needs attention", // 2026-11-23-31dci
  // The configuration subtree. A bare /config serves the first catalog kind, so it is
  // that kind's place — the header names what is on screen, not the area it belongs to.
  "/config": ENTITY_LABEL[ENTITY_KINDS[0]],
  "/config/access": "Permissions",
  "/config/changes": "Changes",
  "/config/installation": "Installation",
  "/config/connection-check": "Connection check",
  "/config/appearance": "Appearance", // 2026-12-03-2ab4c
  "/config/settings": settingsNavName(SETTINGS_NAV[0]),
};

function catalogPlaces(): Record<string, string> {
  return Object.fromEntries(ENTITY_KINDS.map((kind) => [`/config/${kind}`, ENTITY_LABEL[kind]]));
}

// 2026-11-28-9bd1: every former settings page stays a place, so the search still finds it by its
// name; a page that became a section of a group redirects there with that section open.
function settingsPlaces(): Record<string, string> {
  return Object.fromEntries([
    ...SETTING_GROUPS.map((group) => [`/config/settings/${group.id}`, group.name]),
    ...SETTING_KEYS.map((key) => [`/config/settings/${key}`, SETTING_LABEL[key]]),
  ]);
}

/** 2026-11-23-5669a: the dictionary key of each place, so the search names it in the chosen language. 2026-11-22-5485b:
 *  the catalog and settings places too, from the keys the config rail and the studio render. */
export const PLACE_KEYS: Readonly<Record<string, TextKey>> = {
  "/": "shell.place.home",
  "/runs": "shell.nav.runs",
  "/tickets": "shell.nav.tickets",
  "/pull-requests": "shell.nav.pullRequests",
  "/deployments": "deployments.nav",
  "/pocs": "pocs.nav",
  "/pocs/import": "pocs.import.place",
  "/series": "series.nav",
  "/spec-dialog": "shell.nav.workItOut",
  "/spec-dialog/conversations": "shell.place.conversations",
  "/overview": "shell.nav.overview",
  "/delivery": "shell.nav.delivery",
  "/identity": "shell.place.identity",
  "/system": "shell.place.system",
  "/system/tracker": "system.stream.trackerTitle",
  "/system/webhooks": "system.stream.webhooksTitle",
  "/system/chat": "shell.place.chat",
  "/system/config": "shell.place.configReads",
  "/system/catalog": "shell.place.catalog",
  "/system/attention": "shell.place.attention",
  "/config/access": "shell.place.permissions",
  "/config/changes": "shell.place.changes",
  "/config/installation": "shell.place.installation",
  "/config/connection-check": "shell.place.connectionCheck",
  "/config/appearance": "shell.place.appearance",
  "/config": ENTITY_LABEL_KEY[ENTITY_KINDS[0]],
  "/config/settings": settingsNavLabel(SETTINGS_NAV[0]),
  ...Object.fromEntries(ENTITY_KINDS.map((kind) => [`/config/${kind}`, ENTITY_LABEL_KEY[kind]])),
  ...Object.fromEntries(SETTING_GROUPS.map((group) => [`/config/settings/${group.id}`, group.label])),
  ...Object.fromEntries(SETTING_KEYS.map((key) => [`/config/settings/${key}`, SETTING_LABEL_KEY[key]])),
};

/** Every path the header can name, and what it names it. */
export const PLACES: Readonly<Record<string, string>> = Object.freeze({
  ...FIXED_PLACES,
  ...catalogPlaces(),
  ...settingsPlaces(),
});

/**
 * The place a path is, or null where the table names none — a header that guesses is a
 * header that lies the first time a route is added without one.
 */
export function placeForPath(pathname: string | null | undefined): string | null {
  const path = normalisePath(pathname);
  return PLACES[path] ?? runPlace(path) ?? ticketPlace(path) ?? seriesPlace(path);
}

// A run's id is minted per run, so the two run views are the one pair of places the table
// cannot list by path.
function runPlace(path: string): string | null {
  const segments = path.split("/").filter((segment) => segment.length > 0);
  if (segments[0] !== "jobs" || segments.length < 2) return null;
  if (segments.length === 2) return RUN_PLACE;
  return segments.length === 3 && segments[2] === "why" ? RUN_WHY_PLACE : null;
}

// 2026-10-13-9a59p: a ticket is (project, ticket id), both minted outside the dashboard, so its
// page is matched like a run's rather than listed.
function ticketPlace(path: string): string | null {
  const segments = path.split("/").filter((segment) => segment.length > 0);
  return segments[0] === "tickets" && segments.length === 3 ? TICKET_PLACE : null;
}

// 2026-11-23-31dcd: a series' id is minted per series, so its page is matched like a ticket's.
function seriesPlace(path: string): string | null {
  const segments = path.split("/").filter((segment) => segment.length > 0);
  return segments[0] === "series" && segments.length === 2 ? "Series" : null;
}

// A query is a view of a place, never a place of its own; a trailing slash is the same
// path written differently.
function normalisePath(pathname: string | null | undefined): string {
  const path = (pathname ?? "/").split("?")[0].split("#")[0];
  if (path.length > 1 && path.endsWith("/")) return path.slice(0, -1);
  return path.length > 0 ? path : "/";
}

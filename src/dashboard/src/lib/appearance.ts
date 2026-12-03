// 2026-12-03-2ab4a: whether the dashboard shows its light or its dark variant, per browser, kept the way the language
// is (lib/i18n/language.ts). The person's CHOICE is system, light or dark and lives in localStorage; the RESOLVED
// variant is what <html data-appearance> holds — always "light" or "dark", never "system" or nothing, because
// globals.css switches the app colours on it. "system" follows prefers-color-scheme live. pin() lets an installation
// theme with a single variant fix the resolved one without touching the stored choice. Blocked storage leaves the
// choice for this page only; a browser without matchMedia resolves dark.

export type AppearanceChoice = "system" | "light" | "dark";
export type Appearance = "light" | "dark";

export const APPEARANCE_CHOICES: readonly AppearanceChoice[] = ["system", "light", "dark"];

const KEY = "codeably.appearance";
const SYSTEM_LIGHT = "(prefers-color-scheme: light)";

/**
 * Runs inline in <head> before the first paint, so a light page never flashes dark. It repeats resolvedAppearance()
 * in plain ES5 because nothing is bundled yet when it runs; the server-rendered dark stays when it cannot decide.
 * One plain string with the key and query written out: the production build dropped part of an interpolated
 * template here (`")}catch(e){}` after the key), so nothing is interpolated; appearance.test.ts runs this text.
 */
export const APPEARANCE_BOOT_SCRIPT =
  '(function(){var c=null;try{c=window.localStorage.getItem("codeably.appearance")}catch(e){}'
  + 'if(c!=="light"&&c!=="dark"){var m=null;'
  + 'try{m=typeof window.matchMedia==="function"?window.matchMedia("(prefers-color-scheme: light)"):null}catch(e){}'
  + 'c=m&&m.matches?"light":"dark"}document.documentElement.setAttribute("data-appearance",c)})();';

let choice: AppearanceChoice | null = null;
let pinned: Appearance | null = null;
let watched: MediaQueryList | null = null;
const listeners = new Set<() => void>();

function isChoice(value: unknown): value is AppearanceChoice {
  return value === "system" || value === "light" || value === "dark";
}

function storedChoice(): AppearanceChoice | null {
  try {
    const value = window.localStorage.getItem(KEY);
    return isChoice(value) ? value : null;
  } catch {
    return null;
  }
}

function systemQuery(): MediaQueryList | null {
  try {
    return typeof window !== "undefined" && typeof window.matchMedia === "function" ? window.matchMedia(SYSTEM_LIGHT) : null;
  } catch {
    return null;
  }
}

/** The variant the operating system asks for; dark when the browser cannot say. */
export function systemAppearance(): Appearance {
  return systemQuery()?.matches ? "light" : "dark";
}

/** The person's choice: the stored one, else system. */
export function currentAppearanceChoice(): AppearanceChoice {
  choice ??= storedChoice() ?? "system";
  return choice;
}

/** The variant in force: a pin, else the choice, with system resolved against the operating system. */
export function resolvedAppearance(): Appearance {
  if (pinned) return pinned;
  const chosen = currentAppearanceChoice();
  return chosen === "system" ? systemAppearance() : chosen;
}

/** Writes the resolved variant onto <html>, where globals.css reads it. */
export function applyAppearance(): void {
  if (typeof document === "undefined") return;
  document.documentElement.setAttribute("data-appearance", resolvedAppearance());
}

function changed(): void {
  applyAppearance();
  listeners.forEach((listener) => listener());
}

/** The person chose `next`: remembered for this browser, applied, and every reader re-renders. */
export function chooseAppearance(next: AppearanceChoice): void {
  choice = next;
  try {
    window.localStorage.setItem(KEY, next);
  } catch {
    /* kept for this page only */
  }
  changed();
}

/** Fixes the resolved variant regardless of the choice, or releases it with null; storage is left alone. */
export function pinAppearance(variant: Appearance | null): void {
  pinned = variant;
  changed();
}

// The operating system is watched only while someone reads the store, so nothing outlives the page's last reader.
function watchSystem(): void {
  watched = systemQuery();
  watched?.addEventListener?.("change", changed);
}

function unwatchSystem(): void {
  watched?.removeEventListener?.("change", changed);
  watched = null;
}

export function subscribeAppearance(listener: () => void): () => void {
  listeners.add(listener);
  if (listeners.size === 1) watchSystem();
  return () => {
    listeners.delete(listener);
    if (listeners.size === 0) unwatchSystem();
  };
}

/** Tests: start from `next`, or re-read storage on the next read when none is given; any pin is released. */
export function resetAppearance(next?: AppearanceChoice): void {
  choice = next ?? null;
  pinned = null;
  listeners.forEach((listener) => listener());
}

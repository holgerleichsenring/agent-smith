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
/** 2026-12-03-2ab4c: the installation theme's last answer, kept by lib/installationTheme.ts: its style text and pin. */
export const THEME_CACHE_KEY = "codeably.theme";
const SYSTEM_LIGHT = "(prefers-color-scheme: light)";

/**
 * Runs inline in <head> before the first paint, so a light page never flashes dark. It repeats resolvedAppearance()
 * in plain ES5 because nothing is bundled yet when it runs; the server-rendered dark stays when it cannot decide.
 * One plain string with the key and query written out: the production build dropped part of an interpolated
 * template here (`")}catch(e){}` after the key), so nothing is interpolated; appearance.test.ts runs this text.
 * 2026-12-03-2ab4c: it also applies the installation theme cached under codeably.theme — its style element and, for a
 * theme that ships one variant, that variant over the person's choice; the theme's read reconciles after mount.
 * Review of 2ab4c: and it marks <html> from the cached answer — data-theme-active for an active theme, and
 * data-theme-sidebar="brand" for its brand sidebar — so the server-rendered shell paints the brand sidebar and hides
 * the codeably wordmark before React has read anything (lib/installationTheme.ts keeps both marks after mount).
 */
export const APPEARANCE_BOOT_SCRIPT =
  '(function(){var p=null,h=document.documentElement;try{var t=JSON.parse(window.localStorage.getItem("codeably.theme")||"null");'
  + 'if(t){if(typeof t.style==="string"){var s=document.createElement("style");s.id="installation-theme";'
  + 's.textContent=t.style;document.head.appendChild(s)}if(t.pin==="light"||t.pin==="dark")p=t.pin;'
  + 'if(t.answer&&t.answer.active===true){h.setAttribute("data-theme-active","true");'
  + 'if(t.answer.sidebar==="brand")h.setAttribute("data-theme-sidebar","brand")}}}catch(e){}'
  + 'var c=null;try{c=window.localStorage.getItem("codeably.appearance")}catch(e){}'
  + 'if(c!=="light"&&c!=="dark"){var m=null;'
  + 'try{m=typeof window.matchMedia==="function"?window.matchMedia("(prefers-color-scheme: light)"):null}catch(e){}'
  + 'c=m&&m.matches?"light":"dark"}if(p)c=p;h.setAttribute("data-appearance",c)})();';

let choice: AppearanceChoice | null = null;
// undefined until first read: then the cached theme's pin, so the first render already agrees with the boot script.
let pinned: Appearance | null | undefined;
// Review of 2ab4c: the Appearance page's variant preview — wins over a pin and the choice, and is no pin: the switch
// in the profile menu stays the person's, and the installation theme's re-pin on a re-read leaves it in place.
let previewed: Appearance | null = null;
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

function cachedPin(): Appearance | null {
  try {
    const pin = (JSON.parse(window.localStorage.getItem(THEME_CACHE_KEY) ?? "null") as { pin?: unknown } | null)?.pin;
    return pin === "light" || pin === "dark" ? pin : null;
  } catch {
    return null;
  }
}

/** 2026-12-03-2ab4c: the variant an installation theme fixed, or null when the person's choice decides. */
export function pinnedAppearance(): Appearance | null {
  if (pinned === undefined) pinned = typeof window === "undefined" ? null : cachedPin();
  return pinned;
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

/** The variant in force: a page's preview, else a pin, else the choice, with system resolved against the operating
 *  system. */
export function resolvedAppearance(): Appearance {
  if (previewed) return previewed;
  const pin = pinnedAppearance();
  if (pin) return pin;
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

/** Review of 2ab4c: shows `variant` while a page previews it, or ends the preview with null. Neither the stored choice
 *  nor the installation's pin is touched, and pinnedAppearance() never reports a preview. */
export function previewAppearance(variant: Appearance | null): void {
  if (previewed === variant) return;
  previewed = variant;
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

/** Tests: start from `next`, or re-read storage on the next read when none is given; any pin and preview is released
 *  (and the cached theme's pin re-read on the next read). */
export function resetAppearance(next?: AppearanceChoice): void {
  choice = next ?? null;
  pinned = undefined;
  previewed = null;
  listeners.forEach((listener) => listener());
}

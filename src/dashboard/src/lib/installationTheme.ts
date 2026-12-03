import { apiUrl } from "@/lib/apiResponse";
import { pinAppearance, pinnedAppearance, THEME_CACHE_KEY, type Appearance } from "@/lib/appearance";

// 2026-12-03-2ab4c: the installation's theme as the dashboard applies it. GET /api/theme (2026-12-03-2ab4b, anonymous,
// ETag) answers the resolved app-* colours per variant; this module turns them into ONE <style id="installation-theme">
// whose variant blocks swap the same --color-app-* set globals.css swaps for light (2026-12-03-2ab4a), so every derived
// colour follows. The last answer is cached under codeably.theme, where the boot script in <head> applies it before the
// first paint; the read after mount reconciles. A theme that ships one variant pins it through the appearance store.

export type ThemeVariantName = Appearance;

export interface ThemeVariantAnswer {
  /** Every app-* colour by its token name (app-ground ... app-directory), the four states included. */
  colors: Record<string, string>;
  /** With sidebar=brand: side, text, text-soft, mute, faint, hover, line, focus. Null with the neutral sidebar. */
  brandSidebar: Record<string, string> | null;
}

export interface ThemeAnswer {
  active: boolean;
  productName: string | null;
  subtitle: string | null;
  sidebar: string;
  variants: Partial<Record<ThemeVariantName, ThemeVariantAnswer>>;
  fontFamily: string | null;
  radiusPx: number | null;
  hasLogo: boolean;
  version: string | null;
}

/** What codeably.theme holds: the style text and pin the boot script applies, and the answer the shell reads. */
export interface CachedTheme {
  style: string;
  pin: Appearance | null;
  answer: ThemeAnswer;
}

export const THEME_STYLE_ID = "installation-theme";
export const THEME_PATH = "/api/theme";
const VARIANTS: readonly ThemeVariantName[] = ["dark", "light"];
const HEX = /^#[0-9a-fA-F]{6}$/;
const TOKEN = /^app-[a-z-]+$/;
// The server's FontShape (ThemeTokens.cs, 2026-12-03-2ab4b) is the source of truth: font names, commas, quotes, spaces,
// underscores, hyphens and dots. Held again here, with the same class, because the text lands inside a <style>.
export const FONT = /^[A-Za-z0-9 ,'"._-]+$/;

/** Declarations from `values`, each kept only when its name and value are what a theme can hold. */
function declarations(values: Record<string, string>): string {
  return Object.entries(values)
    .filter(([name, value]) => /^--[a-z0-9-]+$/.test(name) && (HEX.test(value) || value.startsWith("color-mix(")))
    .map(([name, value]) => `${name}:${value};`)
    .join("");
}

/** The variables the brand sidebar sets on itself: its app colours and the shell's short names read inside it. */
export function brandSidebarVariables(block: Record<string, string>): Record<string, string> {
  return {
    "--color-app-side": block.side,
    "--color-app-text": block.text,
    "--color-app-text-soft": block["text-soft"],
    "--color-app-mute": block.mute,
    "--color-app-faint": block.faint,
    "--color-app-hover": block.hover,
    "--color-app-line": block.line,
    "--color-app-line-strong": block.line,
    "--ink": block.text,
    "--ink-2": block["text-soft"],
    "--ink-3": block.mute,
    "--brand": block.focus,
    "--brand-ink": block.side,
    "--focus": block.focus,
  };
}

export interface StyleParts {
  /** Per variant: app-* token name to a #rrggbb or a color-mix() of them. */
  colors: Partial<Record<ThemeVariantName, Record<string, string>>>;
  /** Per variant: the sidebar's own variables, written on `sidebarSelector`. */
  sidebar: Partial<Record<ThemeVariantName, Record<string, string>>>;
  sidebarSelector: string;
  fontFamily: string | null;
  radiusPx: number | null;
}

/** The CSS for one theme. `root` decides precedence: the installation's theme writes html:root, which outranks
 *  globals.css's :root[data-appearance]; the Appearance page's preview writes a stronger one on top. */
export function styleText(parts: StyleParts, root: string): string {
  const blocks: string[] = [];
  for (const variant of VARIANTS) {
    const colors = parts.colors[variant];
    if (colors) {
      const vars = Object.fromEntries(
        Object.entries(colors).filter(([token]) => TOKEN.test(token)).map(([token, value]) => [`--color-${token}`, value]),
      );
      blocks.push(`${root}[data-appearance="${variant}"]{${declarations(vars)}}`);
    }
    const sidebar = parts.sidebar[variant];
    if (sidebar) blocks.push(`${root}[data-appearance="${variant}"] ${parts.sidebarSelector}{${declarations(sidebar)}}`);
  }
  const shared: string[] = [];
  if (parts.radiusPx !== null && Number.isInteger(parts.radiusPx) && parts.radiusPx >= 0 && parts.radiusPx <= 64) {
    shared.push(`--r:${parts.radiusPx}px;--radius-md:${parts.radiusPx}px;`);
  }
  if (parts.fontFamily && FONT.test(parts.fontFamily)) shared.push(`--font-sans:${parts.fontFamily};--sans:${parts.fontFamily};`);
  if (shared.length > 0) blocks.push(`${root}, html .mock-shell{${shared.join("")}}`);
  return blocks.join("\n");
}

/** The installation theme's style text: both variant blocks, the brand sidebar, the radius and the font. The sidebar's
 *  block is written only for sidebar=brand, onto any .app-sidebar, so the server-rendered sidebar takes it at once. */
export function themeStyleText(answer: ThemeAnswer): string {
  if (!answer.active) return "";
  const colors: StyleParts["colors"] = {};
  const sidebar: StyleParts["sidebar"] = {};
  for (const variant of VARIANTS) {
    const resolved = answer.variants[variant];
    if (!resolved) continue;
    colors[variant] = resolved.colors;
    if (resolved.brandSidebar) sidebar[variant] = brandSidebarVariables(resolved.brandSidebar);
  }
  return styleText(
    { colors, sidebar, sidebarSelector: ".app-sidebar", fontFamily: answer.fontFamily, radiusPx: answer.radiusPx },
    "html:root",
  );
}

/** The variant a theme fixes: the one it ships when it ships exactly one; null otherwise. */
export function themePin(answer: ThemeAnswer | null): Appearance | null {
  if (!answer?.active) return null;
  const shipped = VARIANTS.filter((variant) => answer.variants[variant]);
  return shipped.length === 1 ? shipped[0] : null;
}

export function themeLogoUrl(answer: ThemeAnswer): string | null {
  return answer.hasLogo && answer.version ? `${apiUrl("/api/theme/logo")}?v=${encodeURIComponent(answer.version)}` : null;
}

/** Writes `css` into the one style element of `id`, appended last in <head> so it follows every stylesheet; an empty
 *  text removes it. */
export function writeStyle(id: string, css: string): void {
  if (typeof document === "undefined") return;
  const existing = document.getElementById(id);
  if (!css) {
    existing?.remove();
    return;
  }
  const element = existing ?? Object.assign(document.createElement("style"), { id });
  element.textContent = css;
  if (!existing) document.head.appendChild(element);
}

export function readCachedTheme(): CachedTheme | null {
  try {
    const cached = JSON.parse(window.localStorage.getItem(THEME_CACHE_KEY) ?? "null") as CachedTheme | null;
    return cached && typeof cached.style === "string" && cached.answer ? cached : null;
  } catch {
    return null;
  }
}

function cache(value: CachedTheme | null): void {
  try {
    if (value) window.localStorage.setItem(THEME_CACHE_KEY, JSON.stringify(value));
    else window.localStorage.removeItem(THEME_CACHE_KEY);
  } catch {
    /* the theme still applies to this page */
  }
}

/** Review of 2ab4c: the marks the boot script sets on <html> from the cache — data-theme-active and
 *  data-theme-sidebar="brand" — kept to `answer`; app-shell.css keys the brand sidebar and the wordmark on them. */
export function markHtml(answer: ThemeAnswer | null): void {
  if (typeof document === "undefined") return;
  const html = document.documentElement;
  if (answer?.active) html.setAttribute("data-theme-active", "true");
  else html.removeAttribute("data-theme-active");
  if (answer?.active && answer.sidebar === "brand") html.setAttribute("data-theme-sidebar", "brand");
  else html.removeAttribute("data-theme-sidebar");
}

/** Applies an answer: the style element, the marks on <html>, the pin, and the cache the boot script reads. An inactive
 *  answer removes all. */
export function applyTheme(answer: ThemeAnswer | null): void {
  const active = answer?.active ? answer : null;
  const style = active ? themeStyleText(active) : "";
  writeStyle(THEME_STYLE_ID, style);
  markHtml(active);
  const pin = themePin(active);
  if (pinnedAppearance() !== pin) pinAppearance(pin);
  cache(active ? { style, pin, answer: active } : null);
}

/** GET /api/theme. Anonymous; the browser revalidates with the ETag, so a repeat is a 304 it answers from its cache. */
export async function fetchTheme(signal?: AbortSignal): Promise<ThemeAnswer> {
  const res = await fetch(apiUrl(THEME_PATH), { signal, cache: "no-cache" });
  if (!res.ok) throw new Error(`${THEME_PATH}: HTTP ${res.status}`);
  return (await res.json()) as ThemeAnswer;
}

import { parseDocument } from "yaml";
import { brandSidebarVariables, styleText, type StyleParts, type ThemeVariantName } from "@/lib/installationTheme";

// 2026-12-03-2ab4c: the Appearance page's draft DESIGN.md. The pickers set only their own keys in the frontmatter
// (yaml's parseDocument keeps every other line as written), the preview turns the draft into CSS the way the server
// resolves a theme, and the brand/state closeness hint is the one judgement the browser makes itself. The theme rule
// is not here: the page asks POST /api/config/settings/theme/check.

export const THEME_VARIANTS: readonly ThemeVariantName[] = ["dark", "light"];

/** The nine colours a variant must carry (2026-12-03-2ab4b), in the order the page shows them. */
export const BRAND_TOKENS = ["app-brand", "app-on-brand"] as const;
export const SURFACE_TOKENS = ["app-ground", "app-side", "app-panel", "app-line", "app-text", "app-text-soft", "app-mute"] as const;
export const REQUIRED_TOKENS: readonly string[] = [...BRAND_TOKENS, ...SURFACE_TOKENS];
/** The optional colours a variant may carry; the server derives each one left out. */
const OPTIONAL_TOKENS = ["app-raised", "app-hover", "app-line-strong", "app-faint", "app-bright", "app-on-bright"];
/** The state colours: fixed in every theme, shown locked. */
export const STATE_TOKENS = ["app-needs", "app-proven", "app-stopped", "app-person"] as const;

const HEX = /^#[0-9a-fA-F]{6}$/;
const FRONTMATTER = /^---\n([\s\S]*?\n)?---(\n|$)/;

/** A token's key in the colors block: the dark name as it is, the light one with -light. */
export function tokenKey(token: string, variant: ThemeVariantName): string {
  return variant === "dark" ? token : `${token}-light`;
}

interface Split {
  yaml: string;
  rest: string;
}

function split(designMd: string): Split | null {
  const match = FRONTMATTER.exec(designMd.replace(/\r\n/g, "\n"));
  return match ? { yaml: match[1] ?? "", rest: designMd.replace(/\r\n/g, "\n").slice(match[0].length) } : null;
}

export interface DraftTokens {
  colors: Record<string, string>;
  fontFamily: string | null;
  radiusPx: number | null;
}

/** What the draft's frontmatter carries; empty when it has none or it is not readable YAML. */
export function readDraft(designMd: string): DraftTokens {
  const parts = split(designMd);
  const empty: DraftTokens = { colors: {}, fontFamily: null, radiusPx: null };
  if (!parts) return empty;
  const doc = parseDocument(parts.yaml);
  if (doc.errors.length > 0) return empty;
  const data = (doc.toJS() ?? {}) as {
    colors?: Record<string, unknown>;
    typography?: { "body-sm"?: { fontFamily?: unknown } };
    rounded?: { md?: unknown };
  };
  const colors = Object.fromEntries(
    Object.entries(data.colors ?? {}).filter((entry): entry is [string, string] => typeof entry[1] === "string"),
  );
  const font = data.typography?.["body-sm"]?.fontFamily;
  const radius = /^(\d+)(px)?$/.exec(String(data.rounded?.md ?? ""));
  return { colors, fontFamily: typeof font === "string" ? font : null, radiusPx: radius ? Number(radius[1]) : null };
}

/** One change to the frontmatter: a path and its new value, or null to remove it. */
export type FrontmatterEdit = { path: string[]; value: string | null };

/**
 * Sets (or removes) only the given keys in DESIGN.md's frontmatter; every other line — the prose, the comments, the
 * quoting — stays byte for byte. A text without frontmatter gains one. Unreadable YAML is returned unchanged: the
 * raw editor is where it gets fixed, and the server's check names the problem.
 */
export function editFrontmatter(designMd: string, edits: FrontmatterEdit[]): string {
  const parts = split(designMd) ?? { yaml: "", rest: designMd.length > 0 ? `\n${designMd}` : "" };
  const doc = parseDocument(parts.yaml);
  if (doc.errors.length > 0) return designMd;
  for (const edit of edits) {
    if (edit.value === null) doc.deleteIn(edit.path);
    else doc.setIn(edit.path, edit.value);
  }
  return `---\n${doc.toString({ lineWidth: 0 })}---\n${parts.rest}`;
}

/** The edits that set one variant's colour. */
export function colourEdit(token: string, variant: ThemeVariantName, hex: string): FrontmatterEdit {
  return { path: ["colors", tokenKey(token, variant)], value: hex.toLowerCase() };
}

/** Whether the draft carries any of a variant's colours. */
export function shipsVariant(tokens: DraftTokens, variant: ThemeVariantName): boolean {
  return REQUIRED_TOKENS.some((token) => tokenKey(token, variant) in tokens.colors);
}

/** 2026-12-03-2ab4d: the variant to edit after a draft arrives — the current one when the draft ships it, else the
 *  one it does ship, so a light-only draft read from screenshots opens on its own pickers instead of an empty variant. */
export function variantToEdit(tokens: DraftTokens, current: ThemeVariantName): ThemeVariantName {
  const other: ThemeVariantName = current === "dark" ? "light" : "dark";
  return !shipsVariant(tokens, current) && shipsVariant(tokens, other) ? other : current;
}

/** The edits that switch a variant on (seeded from `seed`) or off (its required and optional keys removed). */
export function variantEdits(on: boolean, variant: ThemeVariantName, seed: Record<string, string>): FrontmatterEdit[] {
  if (!on) return [...REQUIRED_TOKENS, ...OPTIONAL_TOKENS].map((token) => ({ path: ["colors", tokenKey(token, variant)], value: null }));
  return REQUIRED_TOKENS.filter((token) => HEX.test(seed[token] ?? "")).map((token) => colourEdit(token, variant, seed[token]));
}

/** The variant's colours as written in the draft, by their dark names; only #rrggbb values count. */
export function variantColours(tokens: DraftTokens, variant: ThemeVariantName): Record<string, string> {
  const out: Record<string, string> = {};
  for (const token of [...REQUIRED_TOKENS, ...OPTIONAL_TOKENS]) {
    const value = tokens.colors[tokenKey(token, variant)];
    if (typeof value === "string" && HEX.test(value)) out[token] = value.toLowerCase();
  }
  return out;
}

const mix = (a: string, percent: number, b: string) => `color-mix(in srgb, ${a} ${percent}%, ${b})`;

/** A complete variant from a draft's colours, deriving what is absent with the server's mixes (ThemeDerivation). Null
 *  when a required colour is missing. */
function resolveVariant(colours: Record<string, string>): Record<string, string> | null {
  if (REQUIRED_TOKENS.some((token) => !colours[token])) return null;
  const c = { ...colours };
  c["app-raised"] ??= mix(c["app-text"], 3, c["app-panel"]);
  c["app-hover"] ??= mix(c["app-text"], 8, c["app-panel"]);
  c["app-line-strong"] ??= mix(c["app-text"], 10, c["app-line"]);
  c["app-faint"] ??= c["app-mute"];
  c["app-bright"] ??= c["app-text"];
  c["app-on-bright"] ??= c["app-ground"];
  return c;
}

/** The sidebar's variables for the draft: the brand block (BrandSidebar, 2026-12-03-2ab4c) or the neutral colours. */
function sidebarBlock(c: Record<string, string>, brand: boolean): Record<string, string> {
  if (!brand) {
    return brandSidebarVariables({
      side: c["app-side"], text: c["app-text"], "text-soft": c["app-text-soft"], mute: c["app-mute"], faint: c["app-faint"],
      hover: c["app-hover"], line: c["app-line"], focus: c["app-brand"],
    });
  }
  const on = c["app-on-brand"];
  const brandColour = c["app-brand"];
  return brandSidebarVariables({
    side: brandColour, text: on, "text-soft": on, mute: on, faint: on,
    hover: mix(on, 14, brandColour), line: mix(on, 22, brandColour), focus: on,
  });
}

export interface PreviewInput {
  tokens: DraftTokens;
  sidebar: string;
}

/** The preview's CSS: the draft's variants over everything, the sidebar as the draft has it. Stronger than the
 *  installation theme's html:root, so it wins while the page is open. */
export function previewStyleText({ tokens, sidebar }: PreviewInput): string {
  const parts: StyleParts = { colors: {}, sidebar: {}, sidebarSelector: ".app-sidebar", fontFamily: tokens.fontFamily, radiusPx: tokens.radiusPx };
  for (const variant of THEME_VARIANTS) {
    const resolved = resolveVariant(variantColours(tokens, variant));
    if (!resolved) continue;
    parts.colors[variant] = resolved;
    parts.sidebar[variant] = sidebarBlock(resolved, sidebar === "brand");
  }
  return styleText(parts, "html:root:root");
}

// --- the brand/state closeness hint: CIE76 ΔE in Lab, D65 ------------------------------------------------------------

function toLab(hex: string): [number, number, number] {
  const channel = (i: number) => {
    const v = parseInt(hex.slice(i, i + 2), 16) / 255;
    return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
  };
  const [r, g, b] = [channel(1), channel(3), channel(5)];
  const x = (r * 0.4124 + g * 0.3576 + b * 0.1805) / 0.95047;
  const y = r * 0.2126 + g * 0.7152 + b * 0.0722;
  const z = (r * 0.0193 + g * 0.1192 + b * 0.9505) / 1.08883;
  const f = (t: number) => (t > 0.008856 ? Math.cbrt(t) : 7.787 * t + 16 / 116);
  return [116 * f(y) - 16, 500 * (f(x) - f(y)), 200 * (f(y) - f(z))];
}

/** CIE76 colour difference of two #rrggbb colours. */
export function deltaE76(a: string, b: string): number {
  const [l1, a1, b1] = toLab(a);
  const [l2, a2, b2] = toLab(b);
  return Math.hypot(l1 - l2, a1 - a2, b1 - b2);
}

/** Below this the brand reads as a state colour — a green brand would look like "proven". A hint, never a block. */
export const BRAND_STATE_DELTA_E = 20;

/** The state the brand is closest to when it is closer than BRAND_STATE_DELTA_E, else null. */
export function brandNearState(brand: string, states: Record<string, string>): { state: string; deltaE: number } | null {
  if (!HEX.test(brand)) return null;
  let nearest: { state: string; deltaE: number } | null = null;
  for (const [state, colour] of Object.entries(states)) {
    if (!HEX.test(colour)) continue;
    const deltaE = deltaE76(brand, colour);
    if (deltaE < BRAND_STATE_DELTA_E && (!nearest || deltaE < nearest.deltaE)) nearest = { state, deltaE };
  }
  return nearest;
}

/** The app colours in force for `variant`, read from the page's computed style (the installation theme and the preview
 *  included): <html> is switched to the variant for the read and back, with no paint in between. */
export function readPalette(variant: ThemeVariantName, tokens: readonly string[]): Record<string, string> {
  if (typeof document === "undefined") return {};
  const root = document.documentElement;
  const before = root.getAttribute("data-appearance");
  root.setAttribute("data-appearance", variant);
  const style = getComputedStyle(root);
  const out: Record<string, string> = {};
  for (const token of tokens) {
    const value = style.getPropertyValue(`--color-${token}`).trim().toLowerCase();
    if (HEX.test(value)) out[token] = value;
  }
  if (before === null) root.removeAttribute("data-appearance");
  else root.setAttribute("data-appearance", before);
  return out;
}

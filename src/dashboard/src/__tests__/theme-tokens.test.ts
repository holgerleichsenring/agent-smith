import { describe, it, expect } from "vitest";
import { readFileSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";

// 2026-11-16-0440a: the dashboard's dark theme. DESIGN.md's frontmatter is the one source of the
// app-* colours; globals.css mirrors them by hand, so this test holds the two equal and checks
// that every text colour on every ground it is used on meets WCAG AA (4.5:1).
// 2026-12-03-2ab4a: and the light variant beside it — DESIGN.md's app-*-light keys against globals.css's
// :root[data-appearance="light"] block — with every check run over both. The colours globals.css derives from the
// app set (the stone ladder, primary-pressed) are resolved from their mixes and held to AA as well.

type Variant = "dark" | "light";
type Palette = Record<string, string>;

const here = dirname(fileURLToPath(import.meta.url));
const designMd = readFileSync(join(here, "..", "..", "..", "..", "DESIGN.md"), "utf8");
const globalsCss = readFileSync(join(here, "..", "app", "globals.css"), "utf8");

/** DESIGN.md's app colours of one variant, keyed without the -light suffix. */
function designAppColours(variant: Variant): Palette {
  const all = [...designMd.matchAll(/^ {2}(app-[a-z-]+): "(#[0-9a-f]{6})"$/gm)];
  return Object.fromEntries(all
    .filter((m) => m[1].endsWith("-light") === (variant === "light"))
    .map((m) => [m[1].replace(/-light$/, ""), m[2]]));
}

/** The body of the first `{ … }` block after `opener` in globals.css. */
function block(opener: string): string {
  const start = globalsCss.indexOf(opener);
  expect(start, `globals.css has no ${opener}`).toBeGreaterThanOrEqual(0);
  const open = globalsCss.indexOf("{", start);
  return globalsCss.slice(open + 1, globalsCss.indexOf("\n}", open));
}

const THEME = block("@theme static");
const LIGHT = block(':root[data-appearance="light"]');

function hexAppColours(css: string): Palette {
  return Object.fromEntries([...css.matchAll(/--color-(app-[a-z-]+):\s*(#[0-9a-f]{6});/g)].map((m) => [m[1], m[2]]));
}

function themeAppColours(variant: Variant): Palette {
  return hexAppColours(variant === "dark" ? THEME : LIGHT);
}

const DECLARATIONS: Record<string, string> = Object.fromEntries(
  [...THEME.matchAll(/--color-([a-z0-9-]+):\s*([^;]+);/g)].map((m) => [m[1], m[2].trim()]));

const rgb = (hex: string) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
const hex = (channels: number[]) => `#${channels.map((v) => Math.round(v).toString(16).padStart(2, "0")).join("")}`;

/** A @theme colour as the browser computes it for `palette`: hex, var() of a colour, or a two-colour srgb mix. */
function resolve(value: string, palette: Palette): string {
  if (/^#[0-9a-f]{6}$/.test(value)) return value;
  const reference = /^var\(--color-([a-z0-9-]+)\)$/.exec(value);
  if (reference) {
    const name = reference[1];
    return name.startsWith("app-") ? palette[name] : resolve(DECLARATIONS[name], palette);
  }
  const mix = /^color-mix\(in srgb, (var\([^)]+\)) ([\d.]+)%, (var\([^)]+\))\)$/.exec(value);
  if (!mix) throw new Error(`cannot resolve ${value}`);
  const [a, b, p] = [rgb(resolve(mix[1], palette)), rgb(resolve(mix[3], palette)), Number(mix[2]) / 100];
  return hex(a.map((v, i) => v * p + b[i] * (1 - p)));
}

function derived(name: string, variant: Variant): string {
  return resolve(DECLARATIONS[name], designAppColours(variant));
}

function luminance(colour: string): number {
  const [r, g, b] = rgb(colour)
    .map((v) => v / 255)
    .map((v) => (v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

function contrast(a: string, b: string): number {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
}

const VARIANTS: Variant[] = ["dark", "light"];
const GROUNDS = ["app-ground", "app-side", "app-panel", "app-raised"];
const TEXTS = [
  "app-text", "app-text-soft", "app-mute", "app-faint",
  "app-needs", "app-person", "app-proven", "app-stopped", "app-directory",
];

describe("Theme tokens", () => {
  it.each(VARIANTS)("ThemeTokens_GlobalsMirrorDesignMd_EveryAppColourEqual_%s", (variant) => {
    const design = designAppColours(variant);
    expect(Object.keys(design).length).toBeGreaterThan(10);
    expect(themeAppColours(variant)).toEqual(design);
  });

  // A light key missing on either side would leave that colour dark inside the light page.
  it("ThemeTokens_EveryAppColour_HasALightSibling_InDesignMdAndGlobals", () => {
    const dark = Object.keys(designAppColours("dark")).sort();
    expect(Object.keys(designAppColours("light")).sort()).toEqual(dark);
    expect(Object.keys(themeAppColours("light")).sort()).toEqual(dark);
  });

  it.each(VARIANTS)("ThemeTokens_EveryTextColourOnEveryGround_MeetsAa_%s", (variant) => {
    const c = designAppColours(variant);
    const failing = GROUNDS.flatMap((ground) =>
      TEXTS.filter((text) => contrast(c[text], c[ground]) < 4.5).map((text) => `${text} on ${ground}`));
    expect(failing).toEqual([]);
  });

  it.each(VARIANTS)("ThemeTokens_BrightButton_MeetsAa_%s", (variant) => {
    const c = designAppColours(variant);
    expect(contrast(c["app-on-bright"], c["app-bright"])).toBeGreaterThanOrEqual(4.5);
  });

  // 2026-11-30-a950: the brand orange carries the primary button's text and stands as a focus ring on every ground.
  // 2026-12-03-2ab4a: its pressed state, mixed toward the text, carries the same text.
  it.each(VARIANTS)("ThemeTokens_BrandButton_AndItsPressedState_MeetAa_AndTheBrandStandsOnEveryGround_%s", (variant) => {
    const c = designAppColours(variant);
    expect(contrast(c["app-on-brand"], c["app-brand"])).toBeGreaterThanOrEqual(4.5);
    expect(contrast(c["app-on-brand"], derived("primary-pressed", variant))).toBeGreaterThanOrEqual(4.5);
    expect(GROUNDS.filter((ground) => contrast(c["app-brand"], c[ground]) < 3)).toEqual([]);
  });

  it("ThemeTokens_TheDarkBrand_IsTheWebsiteOrange", () => {
    expect(designAppColours("dark")["app-brand"]).toBe("#ff7a3d");
  });

  it.each(VARIANTS)("ThemeTokens_StoneTextSteps_OnThePanel_MeetAa_%s", (variant) => {
    const panel = designAppColours(variant)["app-panel"];
    const failing = ["stone-700", "stone-800", "stone-950"]
      .filter((step) => contrast(derived(step, variant), panel) < 4.5);
    expect(failing).toEqual([]);
  });

  // 2026-12-03-2ab4a: the derived dark colours replace literals and must look the same; each stays within three units
  // per channel of the literal it replaced (stone-950 had no brighter source than the text and is the text).
  it("ThemeTokens_DerivedDark_StaysWithinThreeUnitsOfTheFormerLiterals", () => {
    const former: Record<string, string> = {
      "stone-100": "#1c1c1f", "stone-200": "#26262a", "stone-300": "#34343a",
      "stone-700": "#c9c9ce", "stone-800": "#dcdce0", "violet-400": "#b4a5f5",
    };
    const drifted = Object.entries(former).filter(([name, literal]) => {
      const now = rgb(derived(name, "dark"));
      return rgb(literal).some((v, i) => Math.abs(v - now[i]) > 3);
    });
    expect(drifted).toEqual([]);
  });

  it("Contrast_HasTeeth_KnownPairs", () => {
    expect(contrast("#000000", "#ffffff")).toBeCloseTo(21, 0);
    expect(contrast("#777777", "#ffffff")).toBeLessThan(4.5);
  });

  it("Resolve_HasTeeth_AMixOfTwoKnownColours", () => {
    expect(resolve("color-mix(in srgb, var(--color-app-a) 50%, var(--color-app-b))", { "app-a": "#000000", "app-b": "#ffffff" }))
      .toBe("#808080");
  });
});

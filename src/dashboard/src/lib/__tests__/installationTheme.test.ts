import { beforeEach, describe, expect, it } from "vitest";
import { APPEARANCE_BOOT_SCRIPT, chooseAppearance, pinnedAppearance, resetAppearance, resolvedAppearance, THEME_CACHE_KEY } from "../appearance";
import { applyTheme, FONT, readCachedTheme, THEME_STYLE_ID, themePin, themeStyleText, type ThemeAnswer } from "../installationTheme";

// 2026-12-03-2ab4c: the installation theme as CSS — both variant blocks, the brand sidebar, the radius on every
// .mock-shell, the pin of a one-variant theme, nothing for an inactive one — and the cache the boot script applies
// before the first paint.

let backing: Map<string, string>;

function stubStorage() {
  backing = new Map();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (k: string) => backing.get(k) ?? null,
      setItem: (k: string, v: string) => void backing.set(k, v),
      removeItem: (k: string) => void backing.delete(k),
    },
  });
}

const DARK = { "app-ground": "#0b0d1a", "app-brand": "#5b6bff", "app-on-brand": "#ffffff", "app-needs": "#e5b450" };
const LIGHT = { "app-ground": "#ffffff", "app-brand": "#0011cc", "app-on-brand": "#ffffff", "app-needs": "#946200" };

function answer(over: Partial<ThemeAnswer> = {}): ThemeAnswer {
  return {
    active: true, productName: "Fleet Console", subtitle: null, sidebar: "neutral",
    variants: { dark: { colors: DARK, brandSidebar: null }, light: { colors: LIGHT, brandSidebar: null } },
    fontFamily: null, radiusPx: null, hasLogo: false, version: "0123456789abcdef", ...over,
  };
}

const styleElement = () => document.getElementById(THEME_STYLE_ID) as HTMLStyleElement | null;

/** The declarations of every rule in the theme's style element that applies to `element`. */
function declarationsFor(element: Element): string {
  const rules = Array.from(styleElement()?.sheet?.cssRules ?? []) as CSSStyleRule[];
  return rules.filter((rule) => element.matches(rule.selectorText)).map((rule) => rule.style.cssText).join(" ");
}

describe("installationTheme", () => {
  beforeEach(() => {
    stubStorage();
    document.documentElement.setAttribute("data-appearance", "dark");
    document.documentElement.removeAttribute("data-theme-active");
    document.documentElement.removeAttribute("data-theme-sidebar");
    resetAppearance();
  });

  it("StyleText_TwoVariants_WritesADarkAndALightBlock", () => {
    const css = themeStyleText(answer());
    expect(css).toContain('html:root[data-appearance="dark"]{--color-app-ground:#0b0d1a;');
    expect(css).toContain('html:root[data-appearance="light"]{--color-app-ground:#ffffff;');
    expect(css).toContain("--color-app-brand:#0011cc;");
    expect(themePin(answer())).toBeNull();
  });

  it("Apply_ALightOnlyTheme_PinsLight_OverADarkChoice", () => {
    chooseAppearance("dark");
    applyTheme(answer({ variants: { light: { colors: LIGHT, brandSidebar: null } } }));
    expect(pinnedAppearance()).toBe("light");
    expect(resolvedAppearance()).toBe("light");
    expect(document.documentElement.getAttribute("data-appearance")).toBe("light");
    expect(styleElement()?.textContent).not.toContain('[data-appearance="dark"]');
    expect(readCachedTheme()?.pin).toBe("light");
  });

  it("Apply_AnInactiveAnswer_WritesNoStyle_AndForgetsTheCache", () => {
    applyTheme(answer());
    expect(styleElement()).not.toBeNull();
    applyTheme({ ...answer(), active: false });
    expect(styleElement()).toBeNull();
    expect(backing.has(THEME_CACHE_KEY)).toBe(false);
    expect(pinnedAppearance()).toBeNull();
  });

  it("Apply_Radius_ReachesAMockShellElement_AsRAndRadiusMd", () => {
    const shell = document.createElement("div");
    shell.className = "mock-shell";
    document.body.appendChild(shell);
    applyTheme(answer({ radiusPx: 6, fontFamily: "Acme Sans, system-ui, sans-serif" }));
    const declared = declarationsFor(shell);
    expect(declared).toMatch(/--r:\s*6px/);
    expect(declared).toMatch(/--radius-md:\s*6px/);
    expect(declared).toContain("Acme Sans");
    expect(declarationsFor(document.documentElement)).toMatch(/--radius-md:\s*6px/);
    shell.remove();
  });

  it("StyleText_BrandSidebar_SetsItsBlockOnTheBrandSidebar", () => {
    const block = { side: "#0011cc", text: "#ffffff", "text-soft": "#ffffff", mute: "#ffffff", faint: "#ffffff", hover: "#2435d1", line: "#3848d4", focus: "#ffffff" };
    const css = themeStyleText(answer({ sidebar: "brand", variants: { light: { colors: LIGHT, brandSidebar: block } } }));
    expect(css).toContain('html:root[data-appearance="light"] .app-sidebar{--color-app-side:#0011cc;');
    expect(css).toContain("--ink-3:#ffffff;");
  });

  it("StyleText_AFontThatCouldLeaveTheRule_IsDropped_AndAnInactiveThemeIsEmpty", () => {
    expect(themeStyleText(answer({ fontFamily: "x;}body{display:none" }))).not.toContain("display");
    expect(themeStyleText({ ...answer(), active: false })).toBe("");
  });

  it("BootScript_TheCachedTheme_IsAppliedBeforeMount_WithItsPin", () => {
    backing.set(THEME_CACHE_KEY, JSON.stringify({ style: "html:root{--r:4px}", pin: "light", answer: answer() }));
    backing.set("codeably.appearance", "dark");
    new Function(APPEARANCE_BOOT_SCRIPT)();
    expect(styleElement()?.textContent).toBe("html:root{--r:4px}");
    expect(document.documentElement.getAttribute("data-appearance")).toBe("light");
    // The store reads the same pin on its first read, so the first render agrees with the paint.
    resetAppearance();
    expect(pinnedAppearance()).toBe("light");
  });

  // Review of 2ab4c: the server-rendered shell paints the brand sidebar and hides the wordmark from the cache alone.
  it("BootScript_ACachedBrandTheme_MarksHtmlActiveAndBrandSidebar", () => {
    backing.set(THEME_CACHE_KEY, JSON.stringify({ style: "", pin: null, answer: answer({ sidebar: "brand" }) }));
    new Function(APPEARANCE_BOOT_SCRIPT)();
    expect(document.documentElement.getAttribute("data-theme-active")).toBe("true");
    expect(document.documentElement.getAttribute("data-theme-sidebar")).toBe("brand");
  });

  it("BootScript_ACachedNeutralTheme_MarksActiveOnly_AndNoCacheMarksNothing", () => {
    new Function(APPEARANCE_BOOT_SCRIPT)();
    expect(document.documentElement.hasAttribute("data-theme-active")).toBe(false);
    backing.set(THEME_CACHE_KEY, JSON.stringify({ style: "", pin: null, answer: answer() }));
    new Function(APPEARANCE_BOOT_SCRIPT)();
    expect(document.documentElement.getAttribute("data-theme-active")).toBe("true");
    expect(document.documentElement.hasAttribute("data-theme-sidebar")).toBe(false);
  });

  it("Apply_KeepsTheHtmlMarksToTheAnswer", () => {
    applyTheme(answer({ sidebar: "brand" }));
    expect(document.documentElement.getAttribute("data-theme-sidebar")).toBe("brand");
    applyTheme({ ...answer(), active: false });
    expect(document.documentElement.hasAttribute("data-theme-active")).toBe(false);
    expect(document.documentElement.hasAttribute("data-theme-sidebar")).toBe(false);
  });

  // Review of 2ab4c: the server's FontShape (ThemeTokens.cs) allows the underscore; the client held a narrower class.
  it("Font_AnUnderscoredName_TheServerAllows_IsWritten", () => {
    expect(FONT.test("Acme_Sans, sans-serif")).toBe(true);
    expect(themeStyleText(answer({ fontFamily: "Acme_Sans, sans-serif" }))).toContain("--font-sans:Acme_Sans, sans-serif;");
  });
});

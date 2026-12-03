import type { TextKey } from "@/lib/i18n/translate";
import type { ThemeVariantName } from "@/lib/installationTheme";

// 2026-12-03-2ab4c, 2ab4d: the Appearance page's words for its tokens and variants — shared by the By-hand form and
// the From-screenshots tab, so a token reads the same in both.

export const TOKEN_LABEL: Record<string, TextKey> = {
  "app-brand": "config.appearance.token.brand",
  "app-on-brand": "config.appearance.token.onBrand",
  "app-ground": "config.appearance.token.ground",
  "app-side": "config.appearance.token.side",
  "app-panel": "config.appearance.token.panel",
  "app-line": "config.appearance.token.line",
  "app-text": "config.appearance.token.text",
  "app-text-soft": "config.appearance.token.textSoft",
  "app-mute": "config.appearance.token.mute",
  "app-needs": "config.appearance.token.needs",
  "app-proven": "config.appearance.token.proven",
  "app-stopped": "config.appearance.token.stopped",
  "app-person": "config.appearance.token.person",
};

export const VARIANT_LABEL: Record<ThemeVariantName, TextKey> = {
  dark: "config.appearance.variant.dark",
  light: "config.appearance.variant.light",
};

/** Hands the browser a DESIGN.md to save; a browser without object URLs (a test) saves nothing. */
export function downloadDesignMd(designMd: string): void {
  if (typeof URL.createObjectURL !== "function") return;
  const url = URL.createObjectURL(new Blob([designMd], { type: "text/markdown" }));
  const link = Object.assign(document.createElement("a"), { href: url, download: "DESIGN.md" });
  link.click();
  URL.revokeObjectURL(url);
}

import { describe, expect, it } from "vitest";
import { readFileSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";
import {
  brandNearState, colourEdit, deltaE76, editFrontmatter, previewStyleText, readDraft, shipsVariant, variantEdits, variantToEdit,
} from "../themeDraft";

// 2026-12-03-2ab4c: the Appearance page's frontmatter writer keeps every line it does not set, byte for byte, on the
// repo's own DESIGN.md; the preview resolves a draft the way the server does; the brand/state hint measures ΔE76.

const repoDesignMd = readFileSync(join(dirname(fileURLToPath(import.meta.url)), "..", "..", "..", "..", "..", "DESIGN.md"), "utf8");

const NINE = {
  "app-ground": "#ffffff", "app-side": "#f7f7f9", "app-panel": "#ffffff", "app-line": "#dcdce3", "app-text": "#18181b",
  "app-text-soft": "#3f3f46", "app-mute": "#6b6b75", "app-brand": "#0011cc", "app-on-brand": "#ffffff",
};

describe("themeDraft", () => {
  it("Frontmatter_OnTheRepoDesignMd_ChangingAppBrand_ChangesThatLineOnly", () => {
    const edited = editFrontmatter(repoDesignMd, [colourEdit("app-brand", "dark", "#123456")]);
    const before = repoDesignMd.split("\n");
    const after = edited.split("\n");
    expect(after).toHaveLength(before.length);
    const changed = before.flatMap((line, i) => (line === after[i] ? [] : [[line, after[i]]]));
    expect(changed).toEqual([['  app-brand: "#ff7a3d"', '  app-brand: "#123456"']]);
  });

  it("Frontmatter_TheLightKey_IsTheSuffixedOne", () => {
    const edited = editFrontmatter(repoDesignMd, [colourEdit("app-brand", "light", "#0011CC")]);
    expect(readDraft(edited).colors["app-brand-light"]).toBe("#0011cc");
    expect(readDraft(edited).colors["app-brand"]).toBe("#ff7a3d");
  });

  it("Frontmatter_AnEmptyDraft_GainsAFrontmatter", () => {
    const edited = editFrontmatter("", [colourEdit("app-brand", "dark", "#0011cc")]);
    expect(edited.startsWith("---\ncolors:\n")).toBe(true);
    expect(readDraft(edited).colors["app-brand"]).toBe("#0011cc");
  });

  it("Frontmatter_UnreadableYaml_IsLeftAsWritten", () => {
    const broken = "---\ncolors: [unclosed\n---\n# prose\n";
    expect(editFrontmatter(broken, [colourEdit("app-brand", "dark", "#0011cc")])).toBe(broken);
  });

  it("Variant_SwitchedOff_LosesItsKeys_SwitchedOnIsSeeded", () => {
    const off = editFrontmatter(repoDesignMd, variantEdits(false, "light", {}));
    expect(shipsVariant(readDraft(off), "light")).toBe(false);
    expect(shipsVariant(readDraft(off), "dark")).toBe(true);
    const on = editFrontmatter(off, variantEdits(true, "light", NINE));
    expect(readDraft(on).colors["app-side-light"]).toBe("#f7f7f9");
  });

  it("Read_FontAndRadius_FromTypographyAndRounded", () => {
    const draft = readDraft(repoDesignMd);
    expect(draft.radiusPx).toBe(12);
    expect(draft.fontFamily).toContain("Inter");
  });

  it("Preview_AFullLightVariant_DerivesTheRest_AndTheBrandSidebarUsesTheOnBrand", () => {
    const md = editFrontmatter("", Object.entries(NINE).map(([token, hex]) => colourEdit(token, "light", hex)));
    const css = previewStyleText({ tokens: readDraft(md), sidebar: "brand" });
    expect(css).toContain('html:root:root[data-appearance="light"]{');
    expect(css).toContain("--color-app-raised:color-mix(in srgb, #18181b 3%, #ffffff);");
    expect(css).toContain('html:root:root[data-appearance="light"] .app-sidebar{--color-app-side:#0011cc;--color-app-text:#ffffff;--color-app-text-soft:#ffffff;');
    expect(css).not.toContain('[data-appearance="dark"]');
  });

  it("Hint_ABrandNearAState_IsNamed_ADistinctOneIsNot", () => {
    expect(deltaE76("#000000", "#ffffff")).toBeCloseTo(100, 0);
    const states = { "app-proven": "#5fbf8a", "app-stopped": "#ef7b6c" };
    expect(brandNearState("#5cbf88", states)?.state).toBe("app-proven");
    expect(brandNearState("#0011cc", states)).toBeNull();
  });
});

// 2026-12-03-2ab4d: a draft read from screenshots opens on the variant it ships.
describe("variantToEdit", () => {
  const lightOnly = [
    "---", "colors:",
    ...["app-ground", "app-side", "app-panel", "app-line", "app-text", "app-text-soft", "app-mute", "app-brand", "app-on-brand"]
      .map((key, i) => `  ${key}-light: "#${String(i).repeat(6)}"`),
    "---", "",
  ].join("\n");

  it("moves to the variant a light-only draft ships", () => {
    expect(variantToEdit(readDraft(lightOnly), "dark")).toBe("light");
  });

  it("keeps the current variant when the draft ships it", () => {
    expect(variantToEdit(readDraft(lightOnly), "light")).toBe("light");
  });

  it("keeps the current variant when the draft ships neither", () => {
    expect(variantToEdit(readDraft("---\ncolors: {}\n---\n"), "dark")).toBe("dark");
  });
});

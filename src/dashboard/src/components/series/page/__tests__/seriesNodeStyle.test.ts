import { describe, it, expect } from "vitest";
import { readFileSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";
import { SERIES_NODE_KINDS } from "../seriesNodeKind";

// 2026-11-30-a950: a ticket tile keeps a neutral border; its state is a coloured word and a bottom edge (--tone). This
// reads series.css itself, because jsdom applies no stylesheet: no kind rule may colour the whole border again.

const css = readFileSync(join(dirname(fileURLToPath(import.meta.url)), "..", "..", "..", "..", "styles", "series.css"), "utf8");

function kindRules(kind: string): string[] {
  const rules = [...css.matchAll(/([^{}]+)\{([^}]*)\}/g)];
  return rules.filter(([, selector]) => selector.split(",").some((s) => s.trim().endsWith(`.sr-node.${kind}`))).map(([, , body]) => body);
}

describe("series node style", () => {
  it("SeriesNode_EveryKind_SetsATone_AndNoFullBorderColour", () => {
    for (const kind of SERIES_NODE_KINDS) {
      const bodies = kindRules(kind);
      expect(bodies.join(";"), kind).toMatch(/--tone:/);
      for (const body of bodies) expect(body, kind).not.toMatch(/(^|[;\s])border(-color)?\s*:/);
    }
  });

  it("SeriesNode_KindRules_HaveTeeth", () => {
    expect(kindRules("merged").length).toBeGreaterThan(0);
  });
});

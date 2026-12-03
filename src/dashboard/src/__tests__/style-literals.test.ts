import { describe, it, expect } from "vitest";
import { readFileSync, readdirSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";

// 2026-12-03-2ab4a: the dashboard switches between light and dark by swapping the app colours on <html>, and an
// installation theme reaches every colour the same way. A literal colour written into a rule takes part in neither:
// it stays what it was in both variants. So a stylesheet names a colour only in a custom property's definition, and
// every rule reads a variable. The mask gradient on a clamped message is the one exception: its #000 is an alpha
// mask, not a colour anyone sees.

const srcDir = join(dirname(fileURLToPath(import.meta.url)), "..");
const LITERAL = /#[0-9a-fA-F]{3,8}\b|rgba?\(/g;
const ALLOWED = [{ file: "styles/mock-parity.css", line: ".mock-tickets .msg .m-clamp.closed.over" }];

/** Comments blanked to spaces, so offsets and line numbers stay those of the file. */
function withoutComments(css: string): string {
  return css.replace(/\/\*[\s\S]*?\*\//g, (comment) => comment.replace(/[^\n]/g, " "));
}

/** Each literal colour in `css` that is not inside a `--name:` definition, as "file:line". */
export function literalColours(css: string, file: string): string[] {
  const text = withoutComments(css);
  const lines = css.split("\n");
  return [...text.matchAll(LITERAL)].flatMap((m) => {
    const before = text.slice(0, m.index);
    const declaration = before.slice(Math.max(before.lastIndexOf("{"), before.lastIndexOf(";")) + 1).trimStart();
    if (declaration.startsWith("--")) return [];
    const line = before.split("\n").length;
    if (ALLOWED.some((allowed) => allowed.file === file && lines[line - 1].startsWith(allowed.line))) return [];
    return [`${file}:${line}`];
  });
}

function stylesheets(): string[] {
  const styles = readdirSync(join(srcDir, "styles")).filter((name) => name.endsWith(".css")).map((name) => `styles/${name}`);
  return ["app/globals.css", ...styles];
}

describe("Stylesheet colour literals", () => {
  it("Stylesheets_EveryRuleReadsAVariable_NoLiteralColourOutsideADefinition", () => {
    const files = stylesheets();
    expect(files.length).toBeGreaterThan(5);
    const offenders = files.flatMap((file) => literalColours(readFileSync(join(srcDir, file), "utf8"), file));
    expect(offenders).toEqual([]);
  });

  it("Rule_HasTeeth_ALiteralInARuleIsFlagged_ADefinitionAndACommentAreNot", () => {
    const css = ":root {\n  --x: #ffffff;\n}\n/* #000 */\n.a { color: var(--x); }\n.b { border: 1px solid #3a3a40; }\n.c { box-shadow: 0 0 1px rgba(0, 0, 0, 0.2); }";
    expect(literalColours(css, "styles/x.css")).toEqual(["styles/x.css:6", "styles/x.css:7"]);
  });
});

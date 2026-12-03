import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { readFileSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";

// 2026-12-03-2ab4c: Config Studio → Appearance — the server's check answer is what the checks panel shows, Save is
// the settings PUT and a refusal shows the server's sentence, 'Back to codeably' saves an empty DESIGN.md, and the
// preview style leaves with the page.

vi.mock("@/lib/auth/session", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/auth/session")>()),
  currentAccessToken: async () => null,
}));

import { AppearancePage, PREVIEW_STYLE_ID } from "../AppearancePage";
import { resetAppearance } from "@/lib/appearance";
import { applyTheme, type ThemeAnswer } from "@/lib/installationTheme";

const designMd = readFileSync(join(dirname(fileURLToPath(import.meta.url)), "..", "..", "..", "..", "..", "..", "DESIGN.md"), "utf8");
const STORED = { designMd, productName: "Fleet Console", subtitle: null, sidebar: "neutral", logo: null, logoMaxKb: 64 };

interface Call { method: string; url: string; body: unknown }
let calls: Call[];
let checkAnswer: string[];
let putAnswer: { status: number; body: unknown };

function json(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });
}

beforeEach(() => {
  calls = [];
  checkAnswer = [];
  putAnswer = { status: 200, body: STORED };
  vi.stubGlobal("fetch", vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = String(input);
    const method = init?.method ?? "GET";
    const body = init?.body ? JSON.parse(String(init.body)) : undefined;
    calls.push({ method, url, body });
    if (url.endsWith("/api/config/settings/theme/check")) return json(200, { problems: checkAnswer });
    if (url.endsWith("/api/config/settings/theme") && method === "PUT") return json(putAnswer.status, putAnswer.body);
    if (url.endsWith("/api/config/settings/theme")) return json(200, STORED);
    return json(404, {});
  }));
});

afterEach(() => {
  vi.unstubAllGlobals();
  applyTheme(null);
  resetAppearance();
});

async function open() {
  const view = render(<AppearancePage />);
  await screen.findByTestId("appearance-product-name");
  return view;
}

describe("AppearancePage", () => {
  it("Checks_TheServersProblems_AreWhatThePanelShows", async () => {
    checkAnswer = ["theme.design_md (dark): app-text #777777 on app-ground #ffffff is 4.48:1; it needs at least 4.5:1 (WCAG 2.1 AA)"];
    await open();
    const problem = await screen.findByTestId("appearance-problem", {}, { timeout: 2000 });
    expect(problem).toHaveTextContent("app-text #777777 on app-ground #ffffff is 4.48:1");
    expect(calls.some((c) => c.method === "POST" && c.url.endsWith("/api/config/settings/theme/check"))).toBe(true);
  });

  it("Save_SendsTheSettingsPut_AndARefusalShowsTheServersSentence", async () => {
    putAnswer = { status: 400, body: { error: "theme.logo_max_kb is 6000; it must be between 1 and 5120" } };
    await open();
    fireEvent.change(screen.getByTestId("appearance-product-name"), { target: { value: "Harbour Desk" } });
    await screen.findByTestId("appearance-check-ok", {}, { timeout: 2000 });
    await act(async () => fireEvent.click(screen.getByTestId("appearance-save")));
    const put = calls.find((c) => c.method === "PUT");
    expect(put?.url).toMatch(/\/api\/config\/settings\/theme$/);
    expect((put?.body as { productName: string }).productName).toBe("Harbour Desk");
    expect(await screen.findByTestId("appearance-save-error")).toHaveTextContent("theme.logo_max_kb is 6000; it must be between 1 and 5120");
  });

  it("Reset_SavesAnEmptyDesignMd", async () => {
    await open();
    await act(async () => fireEvent.click(screen.getByTestId("appearance-reset")));
    const put = calls.find((c) => c.method === "PUT");
    expect((put?.body as { designMd: string }).designMd).toBe("");
  });

  it("Preview_IsWrittenForADraft_AndRemovedOnUnmount", async () => {
    const view = await open();
    expect(document.getElementById(PREVIEW_STYLE_ID)).toBeNull();
    fireEvent.change(screen.getByTestId("appearance-colour-app-brand"), { target: { value: "#0011cc" } });
    await waitFor(() => expect(document.getElementById(PREVIEW_STYLE_ID)?.textContent).toContain("--color-app-brand:#0011cc;"));
    view.unmount();
    expect(document.getElementById(PREVIEW_STYLE_ID)).toBeNull();
  });

  // Review of 2ab4c: the variant preview survives the theme's re-read on focus or save, and ends with the page.
  it("VariantPreview_ATwoVariantThemeReRead_KeepsIt_AndUnmountEndsIt", async () => {
    resetAppearance("dark");
    const view = await open();
    fireEvent.change(screen.getByTestId("appearance-variant"), { target: { value: "light" } });
    expect(document.documentElement.getAttribute("data-appearance")).toBe("light");
    const both: ThemeAnswer = {
      active: true, productName: "Fleet Console", subtitle: null, sidebar: "neutral",
      variants: { dark: { colors: {}, brandSidebar: null }, light: { colors: {}, brandSidebar: null } },
      fontFamily: null, radiusPx: null, hasLogo: false, version: "0123456789abcdef",
    };
    act(() => applyTheme(both));
    expect(document.documentElement.getAttribute("data-appearance")).toBe("light");
    view.unmount();
    expect(document.documentElement.getAttribute("data-appearance")).toBe("dark");
  });
});

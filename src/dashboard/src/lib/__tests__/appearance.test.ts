import { afterEach, beforeEach, describe, expect, it } from "vitest";
import {
  APPEARANCE_BOOT_SCRIPT,
  chooseAppearance,
  currentAppearanceChoice,
  pinAppearance,
  pinnedAppearance,
  previewAppearance,
  resetAppearance,
  resolvedAppearance,
  subscribeAppearance,
} from "../appearance";

// 2026-12-03-2ab4a: the appearance store — a stored choice, a live system preference, a pin that leaves storage
// alone, and a browser that offers neither storage nor matchMedia. The boot script is run as the browser runs it.

const KEY = "codeably.appearance";

let backing: Map<string, string>;
let systemLight: boolean;
let mediaListeners: Set<() => void>;

function stubStorage(blocked = false) {
  backing = new Map();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (k: string) => { if (blocked) throw new Error("blocked"); return backing.get(k) ?? null; },
      setItem: (k: string, v: string) => { if (blocked) throw new Error("blocked"); backing.set(k, v); },
      removeItem: (k: string) => void backing.delete(k),
    },
  });
}

function stubSystem(light: boolean) {
  systemLight = light;
  mediaListeners = new Set();
  Object.defineProperty(window, "matchMedia", {
    configurable: true,
    value: (query: string) => ({
      media: query,
      get matches() { return query === "(prefers-color-scheme: light)" && systemLight; },
      addEventListener: (_: string, listener: () => void) => mediaListeners.add(listener),
      removeEventListener: (_: string, listener: () => void) => mediaListeners.delete(listener),
    }),
  });
}

function systemTurns(light: boolean) {
  systemLight = light;
  mediaListeners.forEach((listener) => listener());
}

const onHtml = () => document.documentElement.getAttribute("data-appearance");

describe("appearance", () => {
  beforeEach(() => {
    stubStorage();
    stubSystem(false);
    document.documentElement.removeAttribute("data-appearance");
    resetAppearance();
  });

  afterEach(() => {
    Object.defineProperty(window, "matchMedia", { configurable: true, value: undefined });
    resetAppearance();
  });

  it("Appearance_NothingStored_IsSystem_ResolvedFromTheOperatingSystem", () => {
    stubSystem(true);
    expect(currentAppearanceChoice()).toBe("system");
    expect(resolvedAppearance()).toBe("light");
  });

  it("Appearance_StoredLight_WinsOverADarkSystem", () => {
    backing.set(KEY, "light");
    resetAppearance();
    expect(currentAppearanceChoice()).toBe("light");
    expect(resolvedAppearance()).toBe("light");
  });

  it("Appearance_Choose_StoresIt_AndSetsTheResolvedVariantOnHtml", () => {
    chooseAppearance("light");
    expect(backing.get(KEY)).toBe("light");
    expect(onHtml()).toBe("light");
    chooseAppearance("system");
    expect(onHtml()).toBe("dark");
  });

  it("Appearance_System_FollowsAMediaChange_WhileSomeoneListens", () => {
    let heard = 0;
    const unsubscribe = subscribeAppearance(() => heard++);
    systemTurns(true);
    expect(resolvedAppearance()).toBe("light");
    expect(onHtml()).toBe("light");
    expect(heard).toBe(1);
    unsubscribe();
    expect(mediaListeners.size).toBe(0);
  });

  it("Appearance_Pin_OverridesTheResolvedVariant_WithoutWritingStorage", () => {
    chooseAppearance("dark");
    pinAppearance("light");
    expect(resolvedAppearance()).toBe("light");
    expect(onHtml()).toBe("light");
    expect(currentAppearanceChoice()).toBe("dark");
    expect(backing.get(KEY)).toBe("dark");
    pinAppearance(null);
    expect(onHtml()).toBe("dark");
  });

  // Review of 2ab4c: the Appearance page's preview is no pin — a re-pin leaves it, and it is never reported as one.
  it("Appearance_Preview_WinsOverAPin_IsNoPin_AndEnds", () => {
    pinAppearance("dark");
    previewAppearance("light");
    expect(resolvedAppearance()).toBe("light");
    expect(pinnedAppearance()).toBe("dark");
    pinAppearance(null);
    expect(resolvedAppearance()).toBe("light");
    expect(onHtml()).toBe("light");
    previewAppearance(null);
    expect(resolvedAppearance()).toBe("dark");
  });

  it("Appearance_BlockedStorage_KeepsTheChoiceForThePage", () => {
    stubStorage(true);
    resetAppearance();
    expect(currentAppearanceChoice()).toBe("system");
    chooseAppearance("light");
    expect(currentAppearanceChoice()).toBe("light");
    expect(resolvedAppearance()).toBe("light");
  });

  it("Appearance_NoMatchMedia_ResolvesDark", () => {
    Object.defineProperty(window, "matchMedia", { configurable: true, value: undefined });
    expect(resolvedAppearance()).toBe("dark");
    expect(() => subscribeAppearance(() => {})()).not.toThrow();
  });

  describe("APPEARANCE_BOOT_SCRIPT", () => {
    const boot = () => new Function(APPEARANCE_BOOT_SCRIPT)();

    it("BootScript_StoredDarkOnALightSystem_SetsDark", () => {
      stubSystem(true);
      backing.set(KEY, "dark");
      boot();
      expect(onHtml()).toBe("dark");
    });

    it("BootScript_NothingStoredOnALightSystem_SetsLight", () => {
      stubSystem(true);
      boot();
      expect(onHtml()).toBe("light");
    });

    it("BootScript_NoMatchMediaAndBlockedStorage_SetsDark", () => {
      Object.defineProperty(window, "matchMedia", { configurable: true, value: undefined });
      stubStorage(true);
      boot();
      expect(onHtml()).toBe("dark");
    });
  });
});

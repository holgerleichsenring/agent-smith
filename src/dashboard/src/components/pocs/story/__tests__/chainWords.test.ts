import { describe, expect, it } from "vitest";
import { translator } from "@/lib/i18n/translate";
import { pocChain } from "@/lib/pocChain";
import { atWords, gistOf, tookWords } from "../chainWords";

// 2026-12-01-7cfbc: a stage's time and a revision's gist, in words.

const t = translator("en");

describe("chainWords", () => {
  it("tookWords_SecondsAndMinutes", () => {
    expect(tookWords(t, 12.4)).toBe("12 s");
    expect(tookWords(t, 70)).toBe("1 min 10 s");
    expect(tookWords(t, null)).toBe("");
    expect(translator("de")("pocs.story.tookMinutes", { minutes: 1, seconds: 10 })).toBe("1 Min. 10 s");
  });

  it("atWords_IsoInTheLocale_EmptyForNone", () => {
    expect(atWords("2026-12-01T14:02:00Z", "en-GB")).toMatch(/2026/);
    expect(atWords(null, "en-GB")).toBe("");
  });

  it("gistOf_StoppedOnItsWayLiveWaiting", () => {
    const blocked = pocChain({ state: "refused", commitSha: null }, null, null);
    expect(gistOf(t, blocked, false)).toEqual({ text: "Stopped at: Upload", tone: "bad" });
    const fresh = pocChain({ state: "admitted", commitSha: null }, null, null);
    expect(gistOf(t, fresh, true).tone).toBe("run");
    expect(gistOf(t, fresh, false).tone).toBe("idle");
    const live = pocChain({ state: "built", commitSha: "a", rolloutState: "healthy", current: true }, null, "https://x.example");
    expect(gistOf(t, live, false)).toEqual({ text: "Live", tone: "ok" });
  });
});

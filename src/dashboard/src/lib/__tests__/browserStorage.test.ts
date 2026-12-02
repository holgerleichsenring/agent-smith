import { describe, expect, it } from "vitest";
import { readRenamed, retiredKey } from "@/lib/browserStorage";

// 2026-12-02-ab71e: a setting kept under agentsmith.* before the rename is copied to codeably.* once.

function memory(entries: Record<string, string> = {}): Storage & { map: Map<string, string> } {
  const map = new Map(Object.entries(entries));
  return {
    map,
    get length() {
      return map.size;
    },
    clear: () => map.clear(),
    getItem: (key) => map.get(key) ?? null,
    key: (index) => [...map.keys()][index] ?? null,
    removeItem: (key) => void map.delete(key),
    setItem: (key, value) => void map.set(key, value),
  };
}

describe("readRenamed", () => {
  it("reads the new key", () => {
    const storage = memory({ "codeably.language": "de", "agentsmith.language": "en" });
    expect(readRenamed(storage, "codeably.language")).toBe("de");
    expect(storage.map.get("agentsmith.language")).toBe("en");
  });

  it("copies the old key once and removes it", () => {
    const storage = memory({ "agentsmith.language": "de" });
    expect(readRenamed(storage, "codeably.language")).toBe("de");
    expect(storage.map.get("codeably.language")).toBe("de");
    expect(storage.map.has("agentsmith.language")).toBe(false);
  });

  it("answers null when neither is kept", () => {
    expect(readRenamed(memory(), "codeably.language")).toBeNull();
  });

  it("returns the old value when the copy is refused", () => {
    const storage = memory({ "agentsmith.language": "de" });
    storage.setItem = () => {
      throw new Error("quota");
    };
    expect(readRenamed(storage, "codeably.language")).toBe("de");
  });

  it("names the old key only for a codeably key", () => {
    expect(retiredKey("codeably.x")).toBe("agentsmith.x");
    expect(retiredKey("other.x")).toBeNull();
  });
});

import { describe, expect, it, vi } from "vitest";
import { announceSettingSaved, onSettingSaved } from "../settingSaved";

// 2026-12-01-7d26: a settings save is announced per key, and only that key's listeners hear it.
describe("settingSaved", () => {
  it("onSettingSaved_SameKey_IsCalled_OtherKey_IsNot_AndUnsubscribeStops", () => {
    const pocs = vi.fn();
    const other = vi.fn();
    const stop = onSettingSaved("pocs", pocs);
    onSettingSaved("limits", other);

    announceSettingSaved("pocs");
    expect(pocs).toHaveBeenCalledTimes(1);
    expect(other).not.toHaveBeenCalled();

    stop();
    announceSettingSaved("pocs");
    expect(pocs).toHaveBeenCalledTimes(1);
  });
});

import { describe, it, expect } from "vitest";
import { renderHook } from "@testing-library/react";
import { useInheritedSandbox } from "../ConfigCatalogProvider";

// 2026-12-02-cd21: the projection is a hint for the Settings form; a form rendered without the
// provider (a test, a page outside the config shell) gets none instead of a thrown error.
describe("useInheritedSandbox", () => {
  it("OutsideTheProvider_ReturnsNull", () => {
    const { result } = renderHook(() => useInheritedSandbox());

    expect(result.current).toBeNull();
  });
});

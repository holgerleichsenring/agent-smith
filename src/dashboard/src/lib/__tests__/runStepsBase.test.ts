import { describe, expect, it } from "vitest";
import { runStepsBase } from "@/lib/runStepsApi";

// 2026-12-01-9351b: a PoC's run is read through its PoC, so its owner and co-makers read it; any other run by its own route.

describe("runStepsBase", () => {
  it("runStepsBase_WithAPoc_ReadsThroughThePoc_ElseTheRunRoute", () => {
    expect(runStepsBase("r 1", 4)).toBe("/api/pocs/4/runs/r%201");
    expect(runStepsBase("r 1")).toBe("/api/runs/r%201");
  });
});

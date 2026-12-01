import { describe, it, expect, vi } from "vitest";
import { render, screen, fireEvent, waitFor } from "@testing-library/react";
import { PocTemplateCheckPanel } from "../PocTemplateCheckPanel";
import { newPocTarget } from "../PocsSettingsForm";

// 2026-12-01-ebf3c: Check template sends the unsaved target and shows every item, ✓ or ⚠, and every filled file.

const checkPocTemplate = vi.fn();

vi.mock("@/lib/configApi", async (original) => ({
  ...(await original<typeof import("@/lib/configApi")>()),
  checkPocTemplate: (...args: unknown[]) => checkPocTemplate(...args),
}));

describe("PocTemplateCheckPanel", () => {
  it("PocTemplateCheckPanel_ShowsEveryItemAndEveryFile_NeverStoppingAtAWarning", async () => {
    checkPocTemplate.mockResolvedValue({
      files: [{ name: "application.yaml", text: "kind: Application\n" }],
      items: [
        { key: "image", ok: true, sentence: "the example image is in the output" },
        { key: "checksum", ok: false, sentence: "variable changes do not restart the pods" },
        { key: "host", ok: true, sentence: "the host is in the output" },
      ],
    });
    const target = { ...newPocTarget(), name: "main" };
    render(<PocTemplateCheckPanel target={target} testId="t" />);
    fireEvent.click(screen.getByTestId("t-toggle"));

    fireEvent.click(screen.getByTestId("t-check-run"));

    await waitFor(() => expect(screen.getByTestId("t-check-items")).toBeInTheDocument());
    expect(checkPocTemplate).toHaveBeenCalledWith(target, expect.anything());
    expect(screen.getByTestId("t-check-item-checksum")).toHaveAttribute("data-ok", "false");
    expect(screen.getByTestId("t-check-item-host")).toHaveAttribute("data-ok", "true");
    expect(screen.getByTestId("t-check-file-application.yaml")).toHaveTextContent("kind: Application");
  });
});

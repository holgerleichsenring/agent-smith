import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { PocFailureLine } from "../PocFailureLine";

// 2026-12-01-b518b: a failed last run's sentence, and the Rollout page link for a deploy only. These cases were proven on
// the list card until 2026-12-02-5301 took the line off it; the PoC's own page still renders it.

const FAILURE = { runId: "r-5", pipeline: "poc-deploy", sentence: "Cloning failed", at: "2026-12-01T10:00:00Z" };

describe("PocFailureLine", () => {
  it("PocFailureLine_ADeployWithASentence_SaysIt_AndLinksTheRolloutPage", () => {
    render(<PocFailureLine pocId={5} failure={FAILURE} testId="f" />);
    expect(screen.getByTestId("f")).toHaveTextContent("The last run failed: Cloning failed");
    expect(screen.getByTestId("f-steps")).toHaveAttribute("href", "/pocs/5/rollouts/r-5");
  });

  it("PocFailureLine_AnotherActWithoutASentence_SaysItFailed_LinksNothing", () => {
    render(<PocFailureLine pocId={5} failure={{ ...FAILURE, pipeline: "poc-stop", sentence: null }} testId="f" />);
    expect(screen.getByTestId("f")).toHaveTextContent("The last run failed.");
    expect(screen.queryByTestId("f-steps")).not.toBeInTheDocument();
  });
});

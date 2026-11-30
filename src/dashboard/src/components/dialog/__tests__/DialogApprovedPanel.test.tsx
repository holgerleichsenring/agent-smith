import { describe, it, expect } from "vitest";
import { render, screen } from "@testing-library/react";
import { DialogApprovedPanel } from "../DialogApprovedPanel";
import type { ApprovedSetView } from "@/types/spec-dialog";

// 2026-09-25-8e51d: the pane shows what a person APPROVED for this ticket — labelled as the
// approval it is, because the branch is what a run reads and the two can differ once a ticket
// has been worked.
describe("DialogApprovedPanel", () => {
  const approved: ApprovedSetView = {
    key: "jira-dpg-1239",
    tracker: "sample-jira",
    approvedAt: "2026-09-20T10:00:00Z",
    approvedBy: "someone",
    approvedInConversation: "s-42",
    repositories: ["repo-a"],
    specs: [
      {
        specId: "p0001a",
        goal: "Make the thing work",
        steps: [],
        tests: [],
        done: ["the thing works"],
        requires: [],
        yaml: "spec: p0001a",
      },
    ],
  };

  // 2026-11-30-a950: the set is stored for the ticket (2026-11-28-db88a), not read off its branch.
  it("names whose approval it shows and says the specs are stored for the ticket", () => {
    render(<DialogApprovedPanel approved={approved} />);

    const line = screen.getByTestId("dialog-approved-approval").textContent ?? "";
    expect(line).toContain("someone");
    expect(line).toContain("stored for the ticket, and a run reads them from there");
    expect(line).not.toContain("ticket branch");
    expect(screen.queryByTestId("dialog-approved-branch-unread")).toBeNull();
  });

  it("says when the ticket's specs could not be read", () => {
    render(<DialogApprovedPanel approved={{ ...approved, specs: [], branchUnread: "503 from the host" }} />);

    expect(screen.getByTestId("dialog-approved-branch-unread").textContent).toContain("503 from the host");
  });

  it("draws every approved spec with its done criteria", () => {
    render(<DialogApprovedPanel approved={approved} />);

    expect(screen.getByTestId("dialog-approved-spec-p0001a").textContent).toContain(
      "Make the thing work",
    );
    expect(screen.getByText("the thing works")).toBeInTheDocument();
  });
});

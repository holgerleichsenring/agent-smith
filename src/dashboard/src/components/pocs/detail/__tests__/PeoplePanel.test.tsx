import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PocMakers } from "@/lib/pocsApi";
import { PeoplePanel } from "../PeoplePanel";

// 2026-12-01-9351b: the People panel names the owner and the co-makers; the owner (or an admin) adds someone from the
// people who may make PoCs and removes a co-maker; only an admin hands the PoC over; a co-maker reads who else is on it.

const candidates = vi.fn();
const add = vi.fn();
const remove = vi.fn();
const owner = vi.fn();

vi.mock("@/lib/pocsApi", () => ({
  getPocMakerCandidates: (...args: unknown[]) => candidates(...args),
  addPocMaker: (...args: unknown[]) => add(...args),
  removePocMaker: (...args: unknown[]) => remove(...args),
  changePocOwner: (...args: unknown[]) => owner(...args),
}));

function makers(over: Partial<PocMakers> = {}): PocMakers {
  return {
    ownerName: "Ann", coMakers: [{ id: 11, name: "Bob", isYou: false }], mayManage: true, mayChangeOwner: false, youOwn: true,
    ...over,
  };
}

beforeEach(() => {
  for (const mock of [candidates, add, remove, owner]) mock.mockReset();
  candidates.mockResolvedValue([
    { subject: "cid-sub", name: "Cid", isCoMaker: false },
    { subject: "bob-sub", name: "Bob", isCoMaker: true },
  ]);
});

describe("PeoplePanel", () => {
  it("PeoplePanel_TheOwner_SeesEveryone_AddsFromThePickerWithoutCurrentCoMakers", async () => {
    const changed = vi.fn();
    add.mockResolvedValue(makers({ coMakers: [{ id: 11, name: "Bob", isYou: false }, { id: 12, name: "Cid", isYou: false }] }));
    render(<PeoplePanel pocId={4} makers={makers()} onChanged={changed} />);

    expect(screen.getByTestId("poc-people-owner")).toHaveTextContent("Ann");
    expect(screen.getByTestId("poc-people-owner")).toHaveTextContent("Owner (you)");
    expect(screen.getByTestId("poc-people-maker-11")).toHaveTextContent("Bob");
    expect(screen.queryByTestId("poc-people-change-owner")).toBeNull();
    fireEvent.click(screen.getByTestId("poc-people-add"));
    const choice = await screen.findByTestId("poc-people-choice");
    expect([...choice.querySelectorAll("option")].map((o) => o.textContent)).toEqual(["Cid"]);
    expect(screen.queryByTestId("poc-people-owner-moves")).toBeNull();
    fireEvent.click(screen.getByTestId("poc-people-confirm"));

    await waitFor(() => expect(add).toHaveBeenCalledWith(4, "cid-sub"));
    expect(await screen.findByTestId("poc-people-maker-12")).toHaveTextContent("Cid");
    expect(changed).toHaveBeenCalled();
  });

  it("PeoplePanel_Remove_TakesTheCoMakerOff", async () => {
    remove.mockResolvedValue(makers({ coMakers: [] }));
    render(<PeoplePanel pocId={4} makers={makers()} onChanged={() => undefined} />);

    fireEvent.click(screen.getByTestId("poc-people-remove-11"));

    await waitFor(() => expect(remove).toHaveBeenCalledWith(4, 11));
    expect(await screen.findByText("Only Ann works on this PoC.")).toBeInTheDocument();
  });

  it("PeoplePanel_AnAdmin_ChangesTheOwner_FromEveryoneIncludingCoMakers", async () => {
    owner.mockResolvedValue(makers({ ownerName: "Bob", coMakers: [{ id: 13, name: "Ann", isYou: false }], youOwn: false, mayChangeOwner: true }));
    render(<PeoplePanel pocId={4} makers={makers({ mayChangeOwner: true, youOwn: false })} onChanged={() => undefined} />);

    fireEvent.click(screen.getByTestId("poc-people-change-owner"));
    const choice = await screen.findByTestId("poc-people-choice");
    expect([...choice.querySelectorAll("option")].map((o) => o.textContent)).toEqual(["Cid", "Bob"]);
    expect(screen.getByTestId("poc-people-owner-moves")).toHaveTextContent("its next runs run there");
    expect(screen.getByTestId("poc-people-owner-moves")).toHaveTextContent("Earlier runs stay where they ran");
    fireEvent.change(choice, { target: { value: "bob-sub" } });
    fireEvent.click(screen.getByTestId("poc-people-confirm"));

    await waitFor(() => expect(owner).toHaveBeenCalledWith(4, "bob-sub"));
    expect(await screen.findByTestId("poc-people-owner")).toHaveTextContent("Bob");
  });

  it("PeoplePanel_ACoMaker_ReadsWhoIsOnIt_AndChangesNothing", () => {
    render(<PeoplePanel pocId={4} makers={makers({ mayManage: false, youOwn: false, coMakers: [{ id: 11, name: "Bob", isYou: true }] })}
      onChanged={() => undefined} />);

    expect(screen.getByTestId("poc-people-maker-11")).toHaveTextContent("Bob (you)");
    expect(screen.getByTestId("poc-people-co-maker-note")).toHaveTextContent("Only the owner can delete it");
    expect(screen.queryByTestId("poc-people-add")).toBeNull();
    expect(screen.queryByTestId("poc-people-remove-11")).toBeNull();
  });

  it("PeoplePanel_NobodyToPick_SaysWhy", async () => {
    candidates.mockResolvedValueOnce([]);
    render(<PeoplePanel pocId={4} makers={makers()} onChanged={() => undefined} />);

    fireEvent.click(screen.getByTestId("poc-people-add"));

    expect(await screen.findByText(/People show up here once they may make PoCs/)).toBeInTheDocument();
  });
});

import { render, screen, fireEvent, waitFor } from "@testing-library/react";
import { describe, it, expect, vi, beforeEach } from "vitest";
import { PendingQuestionCard } from "../PendingQuestionCard";
import { SeriesQuestionBlock } from "@/components/series/page/SeriesQuestionBlock";
import { seriesDetail } from "@/components/series/page/__tests__/seriesFixtures";
import type { PendingQuestionInfo } from "@/types/hub-events";
import { putProjectSecrets } from "@/lib/configApi";

// 2026-11-30-9f35d: a question asking for a project secret is answered by storing it — a password field instead of the text
// input and quick replies; the value goes to the project's secrets route, and only then the answer "set" is sent; a failed
// store sends nothing; without secrets.write the card says who stores it.

const hoisted = vi.hoisted(() => ({ lacks: [] as string[] }));
vi.mock("@/hooks/useLacksPermission", () => ({ useLacksPermission: (p: string) => hoisted.lacks.includes(p) }));
vi.mock("@/lib/configApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/configApi")>()),
  putProjectSecrets: vi.fn(),
}));
const mockedPut = vi.mocked(putProjectSecrets);
const Name = "DISPOSABLE_SQLSERVER_CONNECTION_STRING";
const Value = "Server=db;Password=typed-on-the-card";

const question: PendingQuestionInfo = {
  questionId: "q-1", type: "FreeText", text: `The tests need a database. Store ${Name} as a project secret on this question's card.`,
  context: null, choices: [], defaultAnswer: null, askedAt: "2026-11-30T12:00:00Z", answerDeadlineAt: "2026-12-14T12:00:00Z",
  secretName: Name, project: "alpha",
};

describe("SecretAnswerField", () => {
  beforeEach(() => {
    hoisted.lacks = [];
    mockedPut.mockReset();
    mockedPut.mockResolvedValue({ runId: "run-9", line: "written" });
    vi.unstubAllGlobals();
  });

  it("PendingQuestionCard_SecretQuestion_PutsThenAnswers", async () => {
    const fetchMock = vi.fn().mockResolvedValue({ ok: true, status: 202 });
    vi.stubGlobal("fetch", fetchMock);
    render(<PendingQuestionCard runId="run-1" question={question} />);

    expect(screen.queryByTestId("pending-question-input")).toBeNull();
    const input = screen.getByTestId("secret-answer-input") as HTMLInputElement;
    expect(input.type).toBe("password");
    fireEvent.change(input, { target: { value: Value } });
    fireEvent.click(screen.getByTestId("secret-answer-store"));

    await waitFor(() => expect(screen.getByTestId("pending-question-sent")).toBeInTheDocument());
    expect(mockedPut).toHaveBeenCalledWith("alpha", { set: [{ name: Name, value: Value }] });
    const answered = fetchMock.mock.calls.find((call) => String(call[0]).includes("/api/runs/run-1/answer"))!;
    expect(JSON.parse(answered[1].body)).toEqual({ answer: "set" });
    expect(JSON.stringify(fetchMock.mock.calls)).not.toContain(Value);
  });

  it("PendingQuestionCard_AFailedStore_SendsNothing", async () => {
    const fetchMock = vi.fn().mockResolvedValue({ ok: true, status: 202 });
    vi.stubGlobal("fetch", fetchMock);
    mockedPut.mockRejectedValueOnce(new Error("no master key"));
    render(<PendingQuestionCard runId="run-1" question={question} />);

    fireEvent.change(screen.getByTestId("secret-answer-input"), { target: { value: Value } });
    fireEvent.click(screen.getByTestId("secret-answer-store"));

    expect(await screen.findByTestId("secret-answer-error")).toHaveTextContent("no master key");
    expect(fetchMock).not.toHaveBeenCalled();
    expect((screen.getByTestId("secret-answer-input") as HTMLInputElement).value).toBe("");
  });

  it("PendingQuestionCard_LackingSecretsWrite_ShowsWhoMaySetIt", () => {
    hoisted.lacks = ["secrets.write"];
    render(<PendingQuestionCard runId="run-1" question={question} />);

    expect(screen.getByTestId("secret-answer-who")).toHaveTextContent("Someone with secrets.write in alpha stores this value.");
    expect(screen.queryByTestId("secret-answer-input")).toBeNull();
    expect(screen.queryByTestId("pending-question-input")).toBeNull();
  });

  it("SeriesQuestionBlock_SecretQuestion_ShowsPasswordFieldNotQuickReplies", async () => {
    const onAnswer = vi.fn();
    render(<SeriesQuestionBlock onAnswer={onAnswer} detail={seriesDetail({
      project: "alpha", question: `Store ${Name} as a project secret.`, questionChoices: ["a", "b"], questionRecommended: 0,
      questionSecretName: Name,
    })} />);

    expect(screen.queryByTestId("series-quick-replies")).toBeNull();
    fireEvent.change(screen.getByTestId("secret-answer-input"), { target: { value: Value } });
    fireEvent.click(screen.getByTestId("secret-answer-store"));

    await waitFor(() => expect(onAnswer).toHaveBeenCalledWith("set"));
    expect(mockedPut).toHaveBeenCalledWith("alpha", { set: [{ name: Name, value: Value }] });
  });
});

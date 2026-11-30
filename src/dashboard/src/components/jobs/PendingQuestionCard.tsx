"use client";

import { useCallback, useState } from "react";
import type { PendingQuestionInfo } from "@/types/hub-events";

// p0327: the answer affordance for a waiting_for_input run. Renders the parked
// run's pending question (text, context, choices, timeout default) and posts
// the operator's answer to /api/runs/{runId}/answer — the durable inbox +
// resume sweeper take it from there; the run then continues as the SAME run.
// p0343c (pixel identity): emits the mock's .q-item quick-reply DOM (question
// text, meta line, .q-opts choice buttons) plus the .n-answer free-text row
// with the green "Send & resume run" button. Used inline on the home screen's
// .need cards AND inside the run viewer's dialogue drawer.

import { apiFetch } from "@/lib/apiResponse";
import { SecretAnswerField } from "./SecretAnswerField";
import { useDateLocale, useT } from "@/hooks/useT";

interface Props {
  runId: string;
  question: PendingQuestionInfo;
  /**
   * p0458: an answer this card's own state cannot remember — the surrounding
   * view already knows the run took one, so a re-created card still says so.
   */
  answered?: boolean;
  /** p0458: fires once the run has accepted the answer. */
  onAnswered?: () => void;
  /** 2026-10-13-9a59p: the send button's words; a ticket names the attempt it resumes. */
  label?: string;
}

export function PendingQuestionCard({ runId, question, answered, onAnswered, label }: Props) {
  const t = useT();
  const locale = useDateLocale();
  const [text, setText] = useState("");
  const [posted, setPosted] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const sent = posted || answered === true;

  const submit = useCallback(async (answer: string) => {
    if (!answer.trim() || sent) return;
    setError(null);
    try {
      const res = await apiFetch(`/api/runs/${encodeURIComponent(runId)}/answer`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ answer: answer.trim() }),
      });
      if (res.ok || res.status === 202) {
        setPosted(true);
        onAnswered?.();
      } else {
        // 2026-11-30-9f35d: the route's sentence, when it says one (a secret question not stored yet answers 409 with it).
        const said = typeof res.text === "function" ? (await res.text().catch(() => "")).trim() : "";
        setError(said || `HTTP ${res.status}`);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : t("runs.common2.requestFailed"));
    }
  }, [runId, sent, onAnswered, t]);

  // 2026-11-30-9f35d: a question asking for a project secret is answered by storing it; no text field, no quick replies.
  const secret = question.secretName && question.project ? { name: question.secretName, project: question.project } : null;
  const quick = secret ? [] : question.type === "Approval" ? ["approve", "reject"] : question.choices;

  return (
    <div data-testid="pending-question-card">
      <div className="q-item">
        <div className="qt">{question.text}</div>
        {question.context && <div className="qm">{question.context}</div>}
        {question.defaultAnswer && !sent && (
          <div className="qm">
            {t("runs.question.default", {
              deadline: new Date(question.answerDeadlineAt).toLocaleString(locale),
              answer: question.defaultAnswer,
            })}
          </div>
        )}
        {!sent && quick.length > 0 && (
          <div className="q-opts">
            {quick.map((label) => (
              <button
                key={label}
                type="button"
                className="q-opt"
                data-testid={`pending-question-choice-${label}`}
                onClick={() => submit(label)}
              >
                {label}
              </button>
            ))}
          </div>
        )}
        {sent && (
          <div className="qm" data-testid="pending-question-sent">
            {t("runs.question.sent")}
          </div>
        )}
        {error && (
          <div className="qm" style={{ color: "var(--bad)" }}>
            {error}
          </div>
        )}
      </div>
      {!sent && secret && <SecretAnswerField project={secret.project} secretName={secret.name} onStored={() => submit("set")} />}
      {!sent && !secret && (
        <div className="n-answer" style={{ marginTop: 12 }}>
          <input
            type="text"
            value={text}
            onChange={(e) => setText(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === "Enter") submit(text);
            }}
            placeholder={t("runs.question.placeholder")}
            data-testid="pending-question-input"
          />
          <button
            type="button"
            className="btn primary"
            data-testid="pending-question-submit"
            onClick={() => submit(text)}
          >
            {label ?? t("runs.question.send")}
          </button>
        </div>
      )}
    </div>
  );
}

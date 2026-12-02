"use client";

import type { ReactNode } from "react";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import type { ChainLook } from "@/lib/pocChain";

// 2026-12-01-7cfbc: stages top to bottom — a mark, the stage, its time and the one sentence that matters. 2026-12-02-d593:
// the row drawing of the stepper, shared by a revision's ten stages (ChainStages) and an act run's own steps (ActStages).

// 2026-12-02-d5ff: a note (not followed) and a warning (Argo CD refused) have marks of their own.
const MARKS: Partial<Record<ChainLook, string>> = { done: "✓", bad: "✕", warn: "!", note: "–" };

/** What the mark says to a screen reader: the colour and the glyph alone say nothing there. */
const LOOK_WORDS: Record<ChainLook, TextKey> = {
  done: "pocs.stage.look.done", running: "pocs.stage.look.running", pending: "pocs.stage.look.pending",
  bad: "pocs.stage.look.bad", note: "pocs.stage.look.note", warn: "pocs.stage.look.warn",
};

export interface StageRow {
  /** Unique in the list; the row's test id is `${testId}-${id}`. */
  id: string;
  look: ChainLook;
  label: ReactNode;
  time: string;
  line: ReactNode;
  /** What else belongs under the stage: a link, the live lines. */
  extra?: ReactNode;
}

export function StageList({ rows, testId, label }: { rows: StageRow[]; testId: string; label?: string }) {
  const t = useT();
  return (
    <ol className="poc-chain" data-testid={testId} aria-label={label}>
      {rows.map((row) => (
        <li key={row.id} className={`poc-stage ${row.look}`} data-testid={`${testId}-${row.id}`} data-look={row.look}>
          <span className="poc-stage-mark" role="img" aria-label={t(LOOK_WORDS[row.look])}>{MARKS[row.look] ?? ""}</span>
          <span className="poc-stage-label">{row.label}</span>
          <span className="poc-stage-time">{row.time}</span>
          {row.line && <span className="poc-stage-line">{row.line}</span>}
          {row.extra && <div className="poc-stage-extra">{row.extra}</div>}
        </li>
      ))}
    </ol>
  );
}

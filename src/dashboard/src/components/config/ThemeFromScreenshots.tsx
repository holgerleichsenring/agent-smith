"use client";

import { useEffect, useMemo, useRef, useState, type DragEvent } from "react";
import Link from "next/link";
import { readThemeFromScreenshots } from "@/lib/configApi";
import { ApiResponseError } from "@/lib/apiResponse";
import { runPath } from "@/lib/runPath";
import { useRunEvents } from "@/hooks/useRunEvents";
import { useT } from "@/hooks/useT";
import { readDraft, REQUIRED_TOKENS, THEME_VARIANTS, tokenKey } from "@/lib/themeDraft";
import { EventType, type RunEvent, type RunFinishedEvent, type ThemeDraftReadEvent } from "@/types/hub-events";
import { TOKEN_LABEL, VARIANT_LABEL, downloadDesignMd } from "./appearanceLabels";

// 2026-12-03-2ab4d: the Appearance page's 'From screenshots' tab. Dropped screenshots start a theme-read run on the
// installation; the page follows that run's events until its ThemeDraftRead arrives (the drafted DESIGN.md and what
// the theme check still names) or it ends without one. 'Apply to the form' hands the draft to the By-hand form — no
// request; saving stays the operator's act. The screenshots are shown from the browser's own copies, never fetched.

/** How many screenshots one read takes — the server's per-question image ceiling, for the wording only. */
export const MAX_SCREENSHOTS = 4;

const HEX = /^#[0-9a-fA-F]{6}$/;

function draftOf(events: RunEvent[]): ThemeDraftReadEvent | null {
  return events.find((e): e is ThemeDraftReadEvent => e.type === EventType.ThemeDraftRead) ?? null;
}

function endOf(events: RunEvent[]): RunFinishedEvent | null {
  return events.find((e): e is RunFinishedEvent => e.type === EventType.RunFinished) ?? null;
}

function reasonOf(err: unknown): string {
  if (err instanceof ApiResponseError && err.reason) return err.reason;
  return err instanceof Error ? err.message : String(err);
}

// Operator feedback on 2026-12-03-2ab4d: a read survives leaving the page — the run id and the screenshot count are
// kept for this tab's session, so coming back follows the same run (its events are kept by the server) instead of
// asking for the screenshots again. A new start replaces it; blocked storage keeps it for the page only.
const READ_KEY = "codeably.theme-read";

interface StoredRead { runId: string; count: number }

/** The read this browser tab last started, or null. */
export function storedThemeRead(): StoredRead | null {
  try {
    const value = JSON.parse(window.sessionStorage.getItem(READ_KEY) ?? "null") as StoredRead | null;
    return value && typeof value.runId === "string" && typeof value.count === "number" ? value : null;
  } catch {
    return null;
  }
}

function rememberRead(read: StoredRead | null): void {
  try {
    if (read) window.sessionStorage.setItem(READ_KEY, JSON.stringify(read));
    else window.sessionStorage.removeItem(READ_KEY);
  } catch {
    /* kept for this page only */
  }
}

export function ThemeFromScreenshots({ onApply }: { onApply: (designMd: string) => void }) {
  const t = useT();
  const [files, setFiles] = useState<File[]>([]);
  const [resumed] = useState(() => storedThemeRead());
  const [runId, setRunId] = useState<string | null>(resumed?.runId ?? null);
  const [refusal, setRefusal] = useState<string | null>(null);
  // Review of 2ab4c: each start takes a token; only the latest start's answer lands, so a late first POST cannot
  // overwrite a second.
  const latest = useRef(0);
  const events = useRunEvents(runId);
  const draft = draftOf(events);
  const end = endOf(events);
  const thumbs = useMemo(
    () => (typeof URL.createObjectURL === "function" ? files.map((f) => URL.createObjectURL(f)) : []),
    [files],
  );
  useEffect(() => () => thumbs.forEach((url) => URL.revokeObjectURL(url)), [thumbs]);

  const start = (chosen: File[]) => {
    if (chosen.length === 0) return;
    setFiles(chosen);
    setRunId(null);
    setRefusal(null);
    rememberRead(null);
    const token = ++latest.current;
    readThemeFromScreenshots(chosen).then(
      (id) => {
        if (token !== latest.current) return;
        setRunId(id);
        rememberRead({ runId: id, count: chosen.length });
      },
      (err: unknown) => { if (token === latest.current) setRefusal(reasonOf(err)); },
    );
  };

  const onDrop = (event: DragEvent<HTMLLabelElement>) => {
    event.preventDefault();
    start(Array.from(event.dataTransfer.files));
  };

  return (
    <div data-testid="appearance-shots">
      <label className="ap-drop" onDragOver={(e) => e.preventDefault()} onDrop={onDrop}>
        {t("config.appearance.shots.drop", { max: MAX_SCREENSHOTS })}
        <small>{t("config.appearance.shots.dropHint")}</small>
        <input
          type="file" multiple accept="image/png,image/jpeg,image/webp" className="sr-only"
          onChange={(e) => start(Array.from(e.target.files ?? []))}
          data-testid="appearance-shots-input"
        />
      </label>
      {thumbs.length > 0 && (
        <div className="ap-shots">{thumbs.map((url) => <img key={url} className="ap-shot" src={url} alt="" />)}</div>
      )}
      <p className="ap-note">{t("config.appearance.shots.private")}</p>
      {refusal && <p className="ap-error" role="alert" data-testid="appearance-shots-refused">{t("config.appearance.shots.refused", { reason: refusal })}</p>}
      {runId && <RunState runId={runId} draft={draft} end={end} count={files.length || resumed?.count || 0} />}
      {draft && <DraftTable draft={draft} />}
      {draft && (
        <div className="ap-actions">
          <button type="button" className="btn primary" onClick={() => onApply(draft.designMd)} data-testid="appearance-shots-apply">
            {t("config.appearance.shots.apply")}
          </button>
          <button type="button" className="btn" onClick={() => downloadDesignMd(draft.designMd)}>{t("config.appearance.download")}</button>
        </div>
      )}
    </div>
  );
}

function RunState({ runId, draft, end, count }: { runId: string; draft: ThemeDraftReadEvent | null; end: RunFinishedEvent | null; count: number }) {
  const t = useT();
  const line = draft
    ? t("config.appearance.shots.finished", { count })
    : end
      ? t("config.appearance.shots.failed", { reason: end.summary || end.status })
      : t("config.appearance.shots.reading", { count });
  return (
    <p className={!draft && end ? "ap-error" : "ap-note"} data-testid="appearance-shots-state">
      {line}{" "}
      <Link href={runPath(runId)} target="_blank" rel="noopener" data-testid="appearance-shots-run">{t("config.appearance.shots.run")}</Link>
    </p>
  );
}

function DraftTable({ draft }: { draft: ThemeDraftReadEvent }) {
  const t = useT();
  const tokens = readDraft(draft.designMd);
  const rows = THEME_VARIANTS.flatMap((variant) =>
    REQUIRED_TOKENS.filter((token) => tokens.colors[tokenKey(token, variant)] !== undefined)
      .map((token) => ({ variant, token, hex: tokens.colors[tokenKey(token, variant)] })));
  return (
    <>
      <table className="ap-extract" data-testid="appearance-shots-tokens">
        <tbody>
          {rows.map(({ variant, token, hex }) => (
            <tr key={`${variant}-${token}`}>
              <td>
                <span className="ap-sw" style={HEX.test(hex) ? { background: hex } : undefined} data-testid="appearance-shots-swatch" aria-hidden="true" />
                {t(TOKEN_LABEL[token])} · {t(VARIANT_LABEL[variant])}
              </td>
              <td><code>{hex}</code></td>
            </tr>
          ))}
          {tokens.fontFamily && <tr><td>{t("config.appearance.font")}</td><td>{tokens.fontFamily}</td></tr>}
          {tokens.radiusPx !== null && <tr><td>{t("config.appearance.radius")}</td><td>{tokens.radiusPx}</td></tr>}
        </tbody>
      </table>
      {draft.problems.length > 0 && (
        <ul className="ap-checks" data-testid="appearance-shots-problems" aria-label={t("config.appearance.shots.problems")}>
          <li className="warn"><span className="ap-mark">!</span><span>{t("config.appearance.shots.problems")}</span></li>
          {draft.problems.map((problem) => (
            <li key={problem} className="bad" data-testid="appearance-shots-problem"><span className="ap-mark">✕</span><span>{problem}</span></li>
          ))}
        </ul>
      )}
    </>
  );
}

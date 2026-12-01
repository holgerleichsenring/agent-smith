"use client";

import { useEffect, useRef, useState } from "react";
import { checkPocTemplate, type PocTargetSetting, type PocTemplateCheckReport } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { DrawerSection } from "./formFields";

// 2026-12-01-ebf3c: Check template — the target's template, as the GitOps repo's default branch holds it, filled for an
// example PoC by the render a deploy uses. Unlike DraftCheckPanel's steps, which stop at the first failure, this is a
// checklist that never stops: every item shows ✓ or ⚠ with the server's sentence, and every filled file is shown.
// Needs config.write and diagnostics.probe; a refusal shows as the request's error.

export function PocTemplateCheckPanel({ target, testId }: { target: PocTargetSetting; testId: string }) {
  const t = useT();
  const [report, setReport] = useState<PocTemplateCheckReport | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [running, setRunning] = useState(false);
  const inFlight = useRef<AbortController | null>(null);
  const key = JSON.stringify(target);
  useEffect(() => { setReport(null); setError(null); }, [key]);
  useEffect(() => () => inFlight.current?.abort(), []);

  const run = () => {
    inFlight.current?.abort();
    const controller = new AbortController();
    inFlight.current = controller;
    setRunning(true);
    setReport(null);
    setError(null);
    checkPocTemplate(target, controller.signal)
      .then(setReport)
      .catch((err: Error) => { if (err.name !== "AbortError") setError(err.message); })
      .finally(() => setRunning(false));
  };

  return (
    <DrawerSection title={t("config.pocs.template.title")} testId={testId}>
      <span className="help">{t("config.pocs.template.help")}</span>
      <div className="picks">
        <button type="button" className="pick" disabled={running} onClick={run} data-testid={`${testId}-check-run`}>
          {running ? t("config.draftCheck.running") : t("config.pocs.template.check")}
        </button>
      </div>
      {error && <div className="dsh-body" style={{ color: "var(--bad)" }} data-testid={`${testId}-check-error`}>{error}</div>}
      {report && (
        <>
          <ul className="flex flex-col gap-1" data-testid={`${testId}-check-items`}>
            {report.items.map((item) => (
              <li key={item.key} className="dsh-body" data-testid={`${testId}-check-item-${item.key}`} data-ok={item.ok}
                style={{ color: item.ok ? undefined : "var(--warn)" }}>
                <span aria-label={item.ok ? t("config.draftCheck.passed") : t("config.pocs.template.warning")}>{item.ok ? "✓" : "⚠"}</span>{" "}
                {item.sentence}
              </li>
            ))}
          </ul>
          {report.files.map((file) => (
            <details key={file.name} data-testid={`${testId}-check-file-${file.name}`}>
              <summary className="mono">{file.name}</summary>
              <pre className="mono dsh-body">{file.text}</pre>
            </details>
          ))}
        </>
      )}
    </DrawerSection>
  );
}

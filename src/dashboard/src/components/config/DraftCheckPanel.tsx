"use client";

import { useEffect, useRef, useState } from "react";
import {
  checkConnectionDraft,
  checkPocArgoDraft,
  checkPocBuild,
  checkTrackerDraft,
  type DraftCheckReport,
  type PocArgoSetting,
  type StudioConnection,
  type StudioTracker,
} from "@/lib/configApi";
import { useT } from "@/hooks/useT";


// 2026-10-02-5f89b: the Test action on the connection and tracker forms. It checks the UNSAVED
// draft against its host and renders the server's steps as they came — each with its mark, the
// last one being the first failure. The panel holds no rules: the order, the sentences and the
// stopping point are the server's. Needs config.write and diagnostics.probe; a refusal shows as
// the request's error.

// 2026-12-01-3515a: the registry block's check is gone — codeably holds no registry credential to test.
type Props =
  | { kind: "connections"; draft: StudioConnection }
  | { kind: "trackers"; draft: StudioTracker }
  // 2026-11-23-c81ec: a PoC target's Argo block, checked under the target's name (the ApplicationSet is named after it).
  | { kind: "poc-argo"; target: string; draft: PocArgoSetting; label: string; help: string; testId: string }
  // 2026-12-01-ebf3b: a saved PoC target's build status — no draft, the target's name only.
  | { kind: "poc-build"; target: string; label: string; help: string; testId: string };

export function DraftCheckPanel(props: Props) {
  const t = useT();
  const [report, setReport] = useState<DraftCheckReport | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [running, setRunning] = useState(false);
  const inFlight = useRef<AbortController | null>(null);

  // A draft that changed since the last Test is a different draft; its old answer would lie.
  const key = JSON.stringify([props.kind, "target" in props ? props.target : null, "draft" in props ? props.draft : null]);
  useEffect(() => {
    setReport(null);
    setError(null);
  }, [key]);
  useEffect(() => () => inFlight.current?.abort(), []);

  const run = () => {
    inFlight.current?.abort();
    const controller = new AbortController();
    inFlight.current = controller;
    setRunning(true);
    setReport(null);
    setError(null);
    const ask =
      props.kind === "connections"
        ? checkConnectionDraft(props.draft, controller.signal)
        : props.kind === "trackers"
          ? checkTrackerDraft(props.draft, controller.signal)
          : props.kind === "poc-argo"
            ? checkPocArgoDraft(props.target, props.draft, controller.signal)
            : checkPocBuild(props.target, controller.signal);
    ask
      .then(setReport)
      .catch((err: Error) => {
        if (err.name !== "AbortError") setError(err.message);
      })
      .finally(() => setRunning(false));
  };

  const poc = props.kind === "poc-argo" || props.kind === "poc-build" ? props : null;
  const id = poc?.testId ?? "draft-check";
  return (
    <div className="field" data-testid={id}>
      <label>
        {poc ? poc.label : t("config.draftCheck.label")}{" "}
        <span className="help">{poc ? poc.help : t("config.draftCheck.help")}</span>
      </label>
      <div className="picks">
        <button type="button" className="pick" disabled={running} onClick={run} data-testid={`${id}-run`}>
          {running ? t("config.draftCheck.running") : poc ? poc.label : t("config.draftCheck.run")}
        </button>
      </div>
      {error && (
        <div className="dsh-body" style={{ color: "var(--bad)" }} data-testid={`${id}-error`}>
          {error}
        </div>
      )}
      {report && (
        <ol className="flex flex-col gap-1" data-testid={`${id}-steps`}>
          {report.steps.map((step) => (
            <li
              key={step.key}
              className="dsh-body"
              data-testid={`${id}-step-${step.key}`}
              data-ok={step.ok}
              style={{ color: step.ok ? undefined : "var(--bad)" }}
            >
              <span aria-label={step.ok ? t("config.draftCheck.passed") : t("config.draftCheck.failed")}>{step.ok ? "✓" : "✗"}</span>{" "}
              <strong>{step.label}</strong> — {step.detail}
            </li>
          ))}
        </ol>
      )}
    </div>
  );
}

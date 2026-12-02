import type { T, TextKey } from "@/lib/i18n/translate";
import type { ChainStage } from "@/lib/pocChain";

// 2026-12-01-7cfbc: how a stage's time and a revision's gist are worded. 2026-12-02-29a3b: the story went; the act card,
// the scans and the Deployments table word with these. 2026-12-02-d593: the stepper came back, and atWords with it.

/** A step's duration: "12 s", "1 min 10 s"; empty for none. */
export function tookWords(t: T, seconds: number | null | undefined): string {
  if (!seconds || seconds <= 0) return "";
  const whole = Math.max(1, Math.round(seconds));
  if (whole < 60) return t("pocs.story.took", { seconds: whole });
  return t("pocs.story.tookMinutes", { minutes: Math.floor(whole / 60), seconds: whole % 60 });
}

/** A moment in the UI language: "1 Dec 2026, 14:02". */
export function atWords(iso: string | null | undefined, locale: string): string {
  if (!iso) return "";
  const at = new Date(iso);
  return Number.isNaN(at.getTime()) ? iso : at.toLocaleString(locale, { dateStyle: "medium", timeStyle: "short" });
}

export type GistTone = "ok" | "run" | "bad" | "idle";

/** One revision's gist from its stages: where it stopped, on its way, live, through, or waiting. */
export function gistOf(t: T, stages: ChainStage[], live: boolean): { text: string; tone: GistTone } {
  const bad = stages.find((stage) => stage.look === "bad");
  if (bad) return { text: t("pocs.story.gist.stopped", { stage: t(`pocs.story.stage.${bad.id}` as TextKey) }), tone: "bad" };
  if (stages.some((stage) => stage.look === "running") || live) return { text: t("pocs.story.gist.onItsWay"), tone: "run" };
  const last = stages[stages.length - 1];
  if (last.url) return { text: t("pocs.story.gist.live"), tone: "ok" };
  // 2026-12-02-d5ff: committed, Argo CD did not follow it, and the address has not answered.
  if (stages.some((stage) => stage.look === "note" || stage.look === "warn")) return { text: t("pocs.story.gist.notFollowed"), tone: "idle" };
  if (last.look === "done") return { text: t("pocs.story.gist.done"), tone: "ok" };
  return { text: t("pocs.story.gist.waiting"), tone: "idle" };
}

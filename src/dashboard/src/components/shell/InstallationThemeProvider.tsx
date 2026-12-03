"use client";

import { createContext, useCallback, useContext, useEffect, useLayoutEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { usePathname } from "next/navigation";
import { useSystemBacklog } from "@/hooks/useSubsystemEvents";
import { onSettingSaved } from "@/lib/settingSaved";
import { applyTheme, fetchTheme, readCachedTheme, themeLogoUrl, type ThemeAnswer } from "@/lib/installationTheme";
import { SystemEventType } from "@/types/system-events";

// 2026-12-03-2ab4c: the installation's theme, read once above SignInGate (the shell renders before anyone signs in) and
// outside the routes' boundary. It re-reads on window focus, on a save from the Appearance page and on ConfigChanged,
// which only diagnostics readers receive; the ETag keeps every repeat a 304. The shell reads the answer from here: the
// brand row, the brand sidebar, the powered-by line, the title and the icon.

/** Exported for tests, which hand the shell an answer without a read. */
export const InstallationThemeContext = createContext<ThemeAnswer | null>(null);

/** The installation's active theme, or null when none is set (or it is not read yet). */
export function useInstallationTheme(): ThemeAnswer | null {
  return useContext(InstallationThemeContext);
}

function useConfigEpoch(): number | null {
  const backlog = useSystemBacklog();
  return useMemo(() => {
    for (let i = backlog.length - 1; i >= 0; i--) {
      const event = backlog[i];
      if (event.type === SystemEventType.ConfigChanged) return event.epoch;
    }
    return null;
  }, [backlog]);
}

export function InstallationThemeProvider({ children }: { children: ReactNode }) {
  const [answer, setAnswer] = useState<ThemeAnswer | null>(null);
  const pathname = usePathname();
  const epoch = useConfigEpoch();
  const latest = useRef<AbortController | null>(null);

  const read = useCallback(async () => {
    latest.current?.abort();
    const controller = new AbortController();
    latest.current = controller;
    try {
      const next = await fetchTheme(controller.signal);
      if (controller.signal.aborted) return;
      applyTheme(next);
      setAnswer(next.active ? next : null);
    } catch {
      /* unreachable or refused: the last answer stays, as the cache did before the first paint */
    }
  }, []);

  // The cached answer first, so the shell agrees with what the boot script painted; then the read reconciles.
  // Review of 2ab4c: in a layout effect, so the brand row replaces the wordmark before the hydrated shell paints. Not a
  // lazy useState: the sidebar is server-rendered with no theme, and a first client render from the cache would not
  // hydrate. Until then the boot script's <html> marks paint the brand sidebar and hide the wordmark.
  useLayoutEffect(() => {
    setAnswer(readCachedTheme()?.answer ?? null);
  }, []);

  useEffect(() => {
    void read();
    const onFocus = () => void read();
    window.addEventListener("focus", onFocus);
    const offSaved = onSettingSaved("theme", () => void read());
    return () => {
      window.removeEventListener("focus", onFocus);
      offSaved();
      latest.current?.abort();
    };
  }, [read]);

  // A new config epoch may be a theme save. The backlog's replay can show an old epoch once: one more 304.
  useEffect(() => {
    if (epoch !== null) void read();
  }, [epoch, read]);

  // Next sets the title and the icon from metadata; a route change may set them again, so they are re-applied on it.
  useEffect(() => {
    if (!answer) return;
    if (answer.productName) document.title = answer.productName;
    const logo = themeLogoUrl(answer);
    if (!logo) return;
    const links = Array.from(document.querySelectorAll<HTMLLinkElement>('link[rel~="icon"]'));
    if (links.length === 0) {
      const link = Object.assign(document.createElement("link"), { rel: "icon" });
      document.head.appendChild(link);
      links.push(link);
    }
    for (const link of links) {
      link.removeAttribute("type");
      link.removeAttribute("sizes");
      link.href = logo;
    }
  }, [answer, pathname]);

  return <InstallationThemeContext.Provider value={answer}>{children}</InstallationThemeContext.Provider>;
}

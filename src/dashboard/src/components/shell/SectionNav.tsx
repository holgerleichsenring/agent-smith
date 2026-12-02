"use client";

import type { ReactNode } from "react";
import Link from "next/link";
import { ArrowLeft } from "lucide-react";
import { useT } from "@/hooks/useT";

// 2026-11-16-0440c: the list a settings area keeps beside its pages. The sidebar carries only the
// work; configuration and the running system are reached through the profile, and each brings
// its own sections plus the way back to the work.

// 2026-12-02-29a3a: a page of the work (a PoC) carries one too — its way back leads to its list, and on a phone the list
// is one row that scrolls sideways (strip) instead of a column above the page.

export function SectionNav({ label, testId, back, strip, children }: {
  label: string; testId: string;
  /** Where the way back leads and what it says; the work ("/") when unset. */
  back?: { href: string; label: string };
  /** On a phone, one sideways-scrolling row instead of a column. */
  strip?: boolean;
  children: ReactNode;
}) {
  const t = useT();
  return (
    <nav aria-label={label} data-testid={testId} className={strip ? "mock-shell section-nav strip" : "mock-shell section-nav"}>
      <Link href={back?.href ?? "/"} className="sn-back" data-testid={`${testId}-back`}>
        <ArrowLeft size={14} strokeWidth={2} aria-hidden="true" />
        {back?.label ?? t("shell.nav.backToWork")}
      </Link>
      {children}
    </nav>
  );
}

export function SectionNavGroup({ label }: { label: string }) {
  return (
    <div className="nav-h" data-testid={`section-nav-group-${label}`}>
      {label}
    </div>
  );
}

/** A section list beside the page it belongs to. */
export function WithSectionNav({ nav, children }: { nav: ReactNode; children: ReactNode }) {
  return (
    <div className="with-section-nav">
      {nav}
      <div className="section-body">{children}</div>
    </div>
  );
}

"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import { cn } from "@/lib/utils";

// p0209a: one row of a navigation list. Prop-driven so it has no knowledge of
// routing or activity sources — the parent derives `active` from the current
// route and supplies live/freshness from whatever is readily available.
// 2026-11-16-0440c: the rail it was written for became the flat sidebar; this row
// now draws the configuration and system pages' own section lists.
// p0343c (pixel identity): emits the ratified mock's .nav DOM verbatim —
// .ni icon slot · label · .nc count/freshness pill (.nc.hot for attention).
// When no glyph icon is supplied (SYSTEM subsystem rows), the .ni slot carries
// the live/idle dot so subsystem liveness stays visible.

export interface SectionNavItemProps {
  label: string;
  href: string;
  live?: boolean;
  freshness?: string | null;
  active: boolean;
  /** Live count rendered as the mock's .nc pill. Omitted = no count. */
  count?: number;
  /** Attention state — the count pill goes .nc.hot (amber). */
  hot?: boolean;
  /** The mock's .ni glyph (◉ ? ▶ ≡ ✓ ◈ …). Falls back to the live/idle dot. */
  icon?: string;
  /**
   * p0458: lets an item act on the page it already is on instead of navigating.
   * The href stays real, so the item is still copyable and openable in a tab.
   */
  onClick?: (event: React.MouseEvent<HTMLAnchorElement>) => void;
  /** 2026-12-02-29a3a: a plain row, without the icon slot (a PoC's sections). */
  plain?: boolean;
  /** 2026-12-02-29a3a: a row whose page holds irreversible acts reads red. */
  tone?: "danger";
}

export function SectionNavItem(props: SectionNavItemProps) {
  const t = useT();
  const fresh = props.freshness && props.freshness !== "—" ? props.freshness : null;
  return (
    <Link
      href={props.href}
      data-testid={`section-nav-item-${props.label}`}
      data-active={props.active ? "true" : "false"}
      data-hot={props.hot ? "true" : "false"}
      aria-current={props.active ? "page" : undefined}
      onClick={props.onClick}
      className={cn("nav", props.active && "on", props.tone)}
    >
      {!props.plain && <span className="ni">
        {props.icon ?? (
          <span
            data-testid="section-nav-item-dot"
            className={cn(
              "inline-block h-2 w-2 rounded-full align-middle",
              props.hot
                ? "bg-[var(--run)]"
                : props.live
                ? "bg-[var(--ok)]"
                : "bg-[var(--idle)]",
            )}
            aria-label={props.hot ? t("shell.nav.dot.attention") : props.live ? t("shell.nav.dot.live") : t("shell.nav.dot.idle")}
          />
        )}
      </span>}
      {props.label}
      {props.count !== undefined && (
        <span
          data-testid={`section-nav-count-${props.label}`}
          className={cn("nc", props.hot && "hot")}
        >
          {props.count}
        </span>
      )}
      {fresh && <span className="nc">{fresh}</span>}
    </Link>
  );
}

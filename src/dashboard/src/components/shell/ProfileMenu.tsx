"use client";

import { useEffect, useLayoutEffect, useRef, useState, type CSSProperties, type ReactNode } from "react";
import { createPortal } from "react-dom";
import Link from "next/link";
import { HubConnectionState } from "@microsoft/signalr";
import { Activity, LogIn, LogOut, Server, Settings, ShieldCheck, UserRound, type LucideIcon } from "lucide-react";
import { useJobsHub } from "@/hooks/useJobsHub";
import { useAccessToken } from "@/hooks/useAccessToken";
import { useSessionEnd } from "@/hooks/useSessionEnd";
import { useCallerIdentity } from "@/hooks/useCallerIdentity";
import { useShellScope } from "@/hooks/useShellScope";
import { useLanguage, useT } from "@/hooks/useT";
import { chooseLanguage } from "@/lib/i18n/language";
import { useAppearance } from "@/hooks/useAppearance";
import { APPEARANCE_CHOICES, chooseAppearance, type AppearanceChoice } from "@/lib/appearance";
import { LANGUAGES, type Language, type TextKey } from "@/lib/i18n/translate";
import type { SessionEndReason } from "@/lib/auth/AccessTokenStore";
import { useRuntimeSettings } from "@/lib/runtimeSettings/RuntimeSettingsProvider";
import { useAdminHoldCount } from "@/hooks/useAdminHoldCount";
import { signIn, signOut } from "@/lib/auth/session";
import { cn } from "@/lib/utils";

// 2026-11-16-0440c: the sidebar's foot — who is signed in and the installation they are on, and
// behind it everything that is a setting rather than work: configuration, access, the
// installation, the running system and the caller's identity. It replaces the header's gear and
// account. As before (2026-08-25-4530), an installation with no authority shows no account and
// mounts no identity hook: the foot then names the installation alone.
// 2026-12-01-7cfbb: the settings and the connection status are for a caller the whole shell is for; anyone else (a
// PoC-only caller, one holding nothing yet, or before that is known) sees their identity, the language and sign-out.

const SETTINGS: ReadonlyArray<{ id: string; label: TextKey; href: string; icon: LucideIcon }> = [
  { id: "settings", label: "shell.profile.settings", href: "/config", icon: Settings },
  { id: "access", label: "shell.profile.access", href: "/config/access", icon: ShieldCheck },
  { id: "installation", label: "shell.profile.installation", href: "/config/installation", icon: Server },
  { id: "system", label: "shell.profile.system", href: "/system", icon: Activity },
];

// 2026-08-28-0f46: a session that ENDED reads differently from one that never began.
const WHY_IT_ENDED: Record<SessionEndReason, TextKey> = {
  expired: "shell.profile.sessionExpired",
  "renewal-refused": "shell.profile.sessionEnded",
};

// 2026-11-22-5485a: each language is named in itself and flagged, so a reader who cannot read the page still finds
// their own. Not dictionary entries: the name is the same whichever language is in force.
const LANGUAGE_CHOICES: Record<Language, { flag: string; name: string }> = {
  en: { flag: "\u{1F1EC}\u{1F1E7}", name: "English" },
  de: { flag: "\u{1F1E9}\u{1F1EA}", name: "Deutsch" },
};

// 2026-12-03-2ab4a: the appearance choices, worded in the language in force.
const APPEARANCE_LABELS: Record<AppearanceChoice, TextKey> = {
  system: "shell.profile.appearanceSystem",
  light: "shell.profile.appearanceLight",
  dark: "shell.profile.appearanceDark",
};

export function ProfileMenu({ collapsed }: { collapsed: boolean }) {
  const t = useT();
  const language = useLanguage();
  const { auth } = useRuntimeSettings();
  const full = useShellScope() === "full";
  const { connectionState } = useJobsHub(full);
  const connected = full ? connectionState === HubConnectionState.Connected : null;
  // 2026-12-03-2ab4a: read here, where the shell always mounts it, so a "system" choice follows the operating system
  // while the menu is closed too.
  useAppearance();
  // The document says which language it is in, so a screen reader speaks it in that voice.
  useEffect(() => {
    document.documentElement.lang = language;
  }, [language]);
  if (!auth.authority) {
    return <Foot collapsed={collapsed} name={t("shell.profile.thisInstallation")} connected={connected} />;
  }
  return <Account collapsed={collapsed} connected={connected} />;
}

function Account({ collapsed, connected }: { collapsed: boolean; connected: boolean | null }) {
  const t = useT();
  const token = useAccessToken();
  const ended = useSessionEnd();
  const { identity } = useCallerIdentity(token !== null);

  if (token === null) {
    return (
      <Foot collapsed={collapsed} name={t("shell.profile.notSignedIn")} connected={connected} note={ended ? t(WHY_IT_ENDED[ended]) : undefined}>
        <MenuButton icon={LogIn} label={t("shell.profile.signIn")} testId="profile-sign-in" onClick={() => void signIn()} />
      </Foot>
    );
  }
  return (
    <Foot collapsed={collapsed} name={identity?.subject ?? t("shell.profile.signedIn")} role={identity?.roles[0]} connected={connected}>
      <MenuLink icon={UserRound} label={t("shell.profile.identity")} href="/identity" testId="profile-identity" />
      <MenuButton icon={LogOut} label={t("shell.profile.signOut")} testId="profile-sign-out" onClick={() => void signOut()} />
    </Foot>
  );
}

interface FootProps {
  collapsed: boolean;
  name: string;
  role?: string;
  /** Null hides the connection status and the settings entries. */
  connected: boolean | null;
  note?: string;
  children?: ReactNode;
}

// 2026-11-18: the menu is portalled to <body> and placed fixed against the profile button. Inside the
// sidebar it was clipped by the sidebar's overflow and painted under a page's own sticky section bar
// (a ticket, Work it out) whenever the sidebar was collapsed to icons; out here nothing clips it.
const MENU_GAP = 6;

function anchorOf(button: HTMLElement | null): CSSProperties | null {
  if (!button) return null;
  const rect = button.getBoundingClientRect();
  return { left: rect.left, bottom: window.innerHeight - rect.top + MENU_GAP };
}

function Foot({ collapsed, name, role, connected, note, children }: FootProps) {
  const t = useT();
  const [open, setOpen] = useState(false);
  const [anchor, setAnchor] = useState<CSSProperties | null>(null);
  const root = useRef<HTMLDivElement>(null);
  const button = useRef<HTMLButtonElement>(null);
  const menu = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    if (!open) return;
    const place = () => setAnchor(anchorOf(button.current));
    place();
    window.addEventListener("resize", place);
    window.addEventListener("scroll", place, true);
    return () => {
      window.removeEventListener("resize", place);
      window.removeEventListener("scroll", place, true);
    };
  }, [open, collapsed]);
  useEffect(() => {
    if (!open) return;
    const close = (event: Event) => {
      if (event instanceof KeyboardEvent) {
        if (event.key !== "Escape") return;
        setOpen(false);
        button.current?.focus();
        return;
      }
      const target = event.target as Node;
      if (!root.current?.contains(target) && !menu.current?.contains(target)) setOpen(false);
    };
    document.addEventListener("mousedown", close);
    document.addEventListener("keydown", close);
    return () => {
      document.removeEventListener("mousedown", close);
      document.removeEventListener("keydown", close);
    };
  }, [open]);
  const shown = connected === null ? undefined : t(connected ? "shell.profile.connected" : "shell.profile.offline");
  const status = note ?? [shown, role].filter(Boolean).join(" · ");
  // 2026-11-23-31dci: an admin sees how many admin holds wait under System → Needs attention, on System and on the foot.
  const adminHolds = useAdminHoldCount();

  return (
    <div className="sb-foot" ref={root} data-testid="profile">
      {open && anchor && createPortal(
        <div className="sb-menu" role="menu" ref={menu} style={anchor} data-testid="profile-menu" onClick={() => setOpen(false)}>
          {connected !== null && SETTINGS.map((item) => (
            <MenuLink key={item.href} icon={item.icon} label={t(item.label)} href={item.href} testId={`profile-${item.id}`}
              count={item.id === "system" ? adminHolds : undefined} />
          ))}
          {connected !== null && <div className="sb-menu-rule" role="separator" />}
          <LanguageSwitch />
          <AppearanceSwitch />
          {children && <div className="sb-menu-rule" role="separator" />}
          {children}
        </div>,
        document.body,
      )}
      <button
        ref={button}
        type="button"
        className="sb-who"
        aria-haspopup="menu"
        aria-expanded={open}
        aria-label={collapsed ? t("shell.profile.menuLabel", { name }) : undefined}
        title={name}
        onClick={() => setOpen(!open)}
        data-testid="profile-button"
      >
        <span className="sb-avatar" aria-hidden="true">{name.slice(0, 1).toUpperCase()}</span>
        {(adminHolds ?? 0) > 0 && <span className="sb-dot" data-testid="profile-attention-dot" aria-hidden="true" />}
        {!collapsed && (
          <span className="sb-who-text">
            <span className="sb-who-name" data-testid="profile-name">{name}</span>
            <span className="sb-who-sub" data-testid="profile-status">
              {connected !== null && <span className={cn("sb-live", connected && "on")} data-testid="profile-connection" aria-hidden="true" />}
              {status}
            </span>
          </span>
        )}
      </button>
    </div>
  );
}

/** 2026-11-22-5485a: the language this browser shows the dashboard in, one flag per language; the one in force is checked. */
function LanguageSwitch() {
  const t = useT();
  const language = useLanguage();
  return (
    <div className="sb-menu-lang" role="group" aria-label={t("shell.profile.language")} data-testid="profile-language">
      {LANGUAGES.map((choice) => (
        <button
          key={choice}
          type="button"
          role="menuitemradio"
          aria-checked={choice === language}
          lang={choice}
          title={LANGUAGE_CHOICES[choice].name}
          data-testid={`profile-language-${choice}`}
          onClick={() => chooseLanguage(choice)}
        >
          <span aria-hidden="true">{LANGUAGE_CHOICES[choice].flag}</span>
          {LANGUAGE_CHOICES[choice].name}
        </button>
      ))}
    </div>
  );
}

/** 2026-12-03-2ab4a: light, dark or system for this browser, beside the language; the one chosen is checked.
 *  2026-12-03-2ab4c: an installation theme that ships one variant fixes it — that variant is checked, the switch is
 *  disabled and a line says the installation set it. */
function AppearanceSwitch() {
  const t = useT();
  const { choice, pinned } = useAppearance();
  return (
    <>
      <div className="sb-menu-lang" role="group" aria-label={t("shell.profile.appearance")} data-testid="profile-appearance">
        {APPEARANCE_CHOICES.map((option) => (
          <button
            key={option}
            type="button"
            role="menuitemradio"
            aria-checked={option === (pinned ?? choice)}
            disabled={pinned !== null}
            data-testid={`profile-appearance-${option}`}
            onClick={() => chooseAppearance(option)}
          >
            {t(APPEARANCE_LABELS[option])}
          </button>
        ))}
      </div>
      {pinned && (
        <p className="sb-menu-note" data-testid="profile-appearance-pinned">
          {t("shell.profile.appearancePinned", { variant: t(APPEARANCE_LABELS[pinned]) })}
        </p>
      )}
    </>
  );
}

function MenuLink({ icon: Icon, label, href, testId, count }: {
  icon: LucideIcon; label: string; href: string; testId: string; count?: number;
}) {
  return (
    <Link href={href} role="menuitem" data-testid={testId}>
      <Icon size={15} strokeWidth={1.75} aria-hidden="true" />
      {label}
      {count !== undefined && <span className={cn("sb-count", count > 0 && "hot")} data-testid={`${testId}-count`}>{count}</span>}
    </Link>
  );
}

function MenuButton({ icon: Icon, label, onClick, testId }: { icon: LucideIcon; label: string; onClick: () => void; testId: string }) {
  return (
    <button type="button" role="menuitem" onClick={onClick} data-testid={testId}>
      <Icon size={15} strokeWidth={1.75} aria-hidden="true" />
      {label}
    </button>
  );
}

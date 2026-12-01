"use client";

import { useEffect, type ReactNode } from "react";
import { usePathname, useRouter } from "next/navigation";
import { useShellScope } from "@/hooks/useShellScope";
import { POCS_HOME } from "@/lib/pocAccess";
import { IDENTITY_PATH, NoAccessYet } from "./NoAccessYet";

// 2026-12-01-7cfba: the routes as far as this caller's scope reaches. While the scope is not known yet nothing renders,
// so a page and its loads never start for a caller who may not see them. A caller holding nothing sees NoAccessYet on
// every route but their identity page and the sign-in reply. 2026-12-01-7cfbb: a PoC-only caller is sent from every
// other route to /pocs, and nothing of the route they asked for renders meanwhile.

export const SIGNIN_CALLBACK_PATH = "/signin-callback";

/** The routes every signed-in caller may open whatever they hold. */
export function isOpenToEveryone(pathname: string): boolean {
  return [IDENTITY_PATH, SIGNIN_CALLBACK_PATH].some((open) => pathname === open || pathname.startsWith(`${open}/`));
}

/** Whether a PoC-only caller may stay on this route. */
export function isPocsRoute(pathname: string): boolean {
  return pathname === POCS_HOME || pathname.startsWith(`${POCS_HOME}/`);
}

export function ShellScopeGate({ children }: { children: ReactNode }) {
  const scope = useShellScope();
  const pathname = usePathname() ?? "/";
  const router = useRouter();
  const open = isOpenToEveryone(pathname);
  const sendAway = scope === "pocs" && !open && !isPocsRoute(pathname);
  useEffect(() => {
    if (sendAway) router.replace(POCS_HOME);
  }, [sendAway, router]);
  if (open) return <>{children}</>;
  if (scope === "pending" || sendAway) return null;
  if (scope === "none") return <NoAccessYet />;
  return <>{children}</>;
}

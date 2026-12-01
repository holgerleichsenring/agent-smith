"use client";

import type { ReactNode } from "react";
import { usePathname } from "next/navigation";
import { useShellScope } from "@/hooks/useShellScope";
import { IDENTITY_PATH, NoAccessYet } from "./NoAccessYet";

// 2026-12-01-7cfba: the routes as far as this caller's scope reaches. While the scope is not known yet nothing renders,
// so a page and its loads never start for a caller who may not see them. A caller holding nothing sees NoAccessYet on
// every route but their identity page and the sign-in reply.

export const SIGNIN_CALLBACK_PATH = "/signin-callback";

/** The routes every signed-in caller may open whatever they hold. */
export function isOpenToEveryone(pathname: string): boolean {
  return [IDENTITY_PATH, SIGNIN_CALLBACK_PATH].some((open) => pathname === open || pathname.startsWith(`${open}/`));
}

export function ShellScopeGate({ children }: { children: ReactNode }) {
  const scope = useShellScope();
  const pathname = usePathname() ?? "/";
  if (isOpenToEveryone(pathname)) return <>{children}</>;
  if (scope === "pending") return null;
  if (scope === "none") return <NoAccessYet />;
  return <>{children}</>;
}

"use client";

import { createContext, useRef, type ReactNode } from "react";
import { useAccessToken } from "@/hooks/useAccessToken";
import { useAuthRequirements } from "@/hooks/useAuthRequirements";
import { useCallerIdentity } from "@/hooks/useCallerIdentity";
import { useSignInSettled } from "@/hooks/useSignInSettled";
import { isSilentReturnFrame } from "@/lib/auth/silentReturnFrame";
import { useRuntimeSettings } from "@/lib/runtimeSettings/RuntimeSettingsProvider";
import { shellScope, type ShellScope } from "@/lib/shellScope";

// 2026-12-01-7cfba: the shell scope, worked out ONCE above every route and read through useShellScope. Each consumer
// asking the hooks itself would read the server's requirements once per consumer.
//
// A token renewal swaps the token, and the identity hook starts over at null for the new one. The scope this tab
// already knew stands until the new answer lands, so a renewal never blanks the page a person is working in.

/** No provider (a test, a surface outside the layout) is the shell as it was: everything, the server decides. */
export const ShellScopeContext = createContext<ShellScope>("full");

export function ShellScopeProvider({ children }: { children: ReactNode }) {
  return <ShellScopeContext.Provider value={useScopeOfThisTab()}>{children}</ShellScopeContext.Provider>;
}

function useScopeOfThisTab(): ShellScope {
  const { auth } = useRuntimeSettings();
  const settled = useSignInSettled();
  const token = useAccessToken();
  const requirements = useAuthRequirements();
  const read = useCallerIdentity(token !== null);
  const known = useRef<ShellScope | null>(null);
  const scope = shellScope({
    silentFrame: isSilentReturnFrame(),
    authority: !!auth.authority,
    settled,
    tokenHeld: token !== null,
    enforced: requirements?.enforced ?? null,
    identityAnswered: read.identity !== null || read.refusal !== null || read.failure !== null,
    identity: read.identity,
  });
  if (scope !== "pending") known.current = token === null ? null : scope;
  return scope === "pending" && token !== null && known.current !== null ? known.current : scope;
}

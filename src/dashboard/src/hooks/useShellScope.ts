"use client";

import { useContext } from "react";
import { ShellScopeContext } from "@/components/shell/ShellScopeProvider";
import type { ShellScope } from "@/lib/shellScope";

// 2026-12-01-7cfba: how much of the product the shell offers this caller, as ShellScopeProvider worked it out.
export function useShellScope(): ShellScope {
  return useContext(ShellScopeContext);
}
